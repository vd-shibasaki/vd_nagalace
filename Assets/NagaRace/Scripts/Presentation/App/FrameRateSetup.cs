using UnityEngine;

namespace NagaRace.Presentation.App
{
    /// <summary>
    /// 起動時にフレームレートを明示する（16 P-01）。指定しないとモバイルの既定は 30fps になり、
    /// 葉脈炉の「ぴったり始動」の手触りやカメラの動きが重く見える。
    /// レースのシミュレーションは固定 20Hz の Tick なので、描画のフレームレートは結果に影響しない。
    /// TODO: 端末の性能ごとの品質の段（III-3）を入れるときに、低性能端末は 30 に落とす判定をここへ足す
    /// </summary>
    public static class FrameRateSetup
    {
        private const int TargetFrameRate = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            UnityEngine.Application.targetFrameRate = TargetFrameRate;
        }
    }
}
