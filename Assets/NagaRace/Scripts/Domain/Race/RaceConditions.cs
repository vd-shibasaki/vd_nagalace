namespace NagaRace.Domain.Race
{
    public enum Weather
    {
        Sunny,
        Cloudy,
        Rain,
        HeavyRain,
        Wind,
        /// <summary>【2026-11-27】台風: 夏と秋だけ。必ず増水し、水面がとても荒れ、危険度が2上がる（04 §2.1）。保存との互換のため末尾に足す。</summary>
        Typhoon,
    }

    public enum WaterLevel
    {
        Low,
        Normal,
        High,
    }

    /// <summary>レースの天候・水量（04 §2.1）と、大会の格による流れの速さ（04 §2.2）。</summary>
    public sealed class RaceConditions
    {
        public RaceConditions(Weather weather, WaterLevel waterLevel, double flowSpeedMultiplier = 1.0)
        {
            Weather = weather;
            WaterLevel = waterLevel;
            FlowSpeedMultiplier = flowSpeedMultiplier > 0 ? flowSpeedMultiplier : 1.0;
        }

        public static RaceConditions Default => new RaceConditions(Weather.Sunny, WaterLevel.Normal);

        public Weather Weather { get; }
        public WaterLevel WaterLevel { get; }

        /// <summary>大会の格による流れの速さの倍率（格が上ほど速い。04 §2.2）。全区間の流速に掛ける。</summary>
        public double FlowSpeedMultiplier { get; }

        /// <summary>流れの速さの倍率だけを差し替えた条件。</summary>
        public RaceConditions WithFlowSpeed(double multiplier) => new RaceConditions(Weather, WaterLevel, multiplier);
    }
}
