using System;
using System.Collections;
using System.IO;
using System.Linq;
using NagaRace.Domain.Race;
using NagaRace.Presentation.Race;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NagaRace.Tests.PlayMode
{
    /// <summary>
    /// 10 H-01「レース中、自キャラが常に識別できる」と M2 完了条件「自分のキャラがどれか・何位かが常に分かる」。
    /// </summary>
    public class RaceViewTests
    {
        private const int MaxFrames = 4000;

        [UnitySetUp]
        public IEnumerator LoadRaceScene()
        {
            // 実時間に依存させず、1フレーム = 1/30 秒として進める
            Time.captureDeltaTime = 1f / 30f;
            SceneManager.LoadScene("Race");
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator ResetTime()
        {
            Time.captureDeltaTime = 0f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator H01_全コースで自キャラが常に画面内にいて順位が表示される()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            Assert.IsNotNull(presenter, "Race シーンに RacePresenter がありません");

            // NAGARACE_SCREENSHOT_COURSES=kotogawa,minatooka のように絞れる（見た目の調整を早く回すため）
            string only = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_COURSES");
            for (int course = 0; course < presenter.CourseIds.Count; course++)
            {
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), presenter.CourseIds[course]) < 0) continue;
                presenter.StartRace(course, 3);
                presenter.ConfirmPanel();
                yield return FinishPreheat(presenter);
                presenter.PlaybackSpeed = 4f;
                int frames = 0;
                int outOfView = 0;
                while (!presenter.Simulator.IsFinished && frames < MaxFrames)
                {
                    yield return null;
                    frames++;
                    if (!IsInView(presenter.RaceCamera, presenter.PlayerWorldPosition)) outOfView++;

                    int rank = presenter.Simulator.Racers[presenter.PlayerIndex].Rank;
                    StringAssert.Contains($"<b>{rank}</b>", presenter.Hud.RankLabel);
                }

                Assert.IsTrue(presenter.Simulator.IsFinished, $"{presenter.CourseIds[course]}: レースが終わりません");
                Assert.AreEqual(0, outOfView, $"{presenter.CourseIds[course]}: 自キャラが画面外に出たフレームがあります（{outOfView}/{frames}）");

                // ゴール後のカメラでも自キャラが映っている
                for (int i = 0; i < 30; i++) yield return null;
                Assert.IsTrue(IsInView(presenter.RaceCamera, presenter.PlayerWorldPosition), "ゴール後に自キャラが画面外");
            }
        }

        [UnityTest]
        public IEnumerator 全体カメラでも自キャラが画面内にいる()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            presenter.StartRace(0, 5);
            presenter.ConfirmPanel();
            yield return FinishPreheat(presenter);
            presenter.PlaybackSpeed = 4f;
            presenter.CameraController.Mode = RaceCameraMode.WidePack;
            for (int i = 0; i < 30; i++) yield return null;

            int outOfView = 0;
            int frames = 0;
            while (!presenter.Simulator.Racers[presenter.PlayerIndex].IsFinished && frames < MaxFrames)
            {
                yield return null;
                frames++;
                if (!IsInView(presenter.RaceCamera, presenter.PlayerWorldPosition)) outOfView++;
            }

            Assert.AreEqual(0, outOfView, $"全体カメラで自キャラが画面外（{outOfView}/{frames}）");
        }

        [UnityTest]
        public IEnumerator H02_葉脈炉の状態がボタンの文字と色で切り替わる()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            presenter.StartRace(0, 7);
            presenter.ConfirmPanel();
            yield return FinishPreheat(presenter);
            presenter.PlaybackSpeed = 4f;
            var sim = presenter.Simulator;
            var me = sim.Racers[presenter.PlayerIndex];

            // 始動できるまで待つ（【Q-15】葉力は廃止。冷却中でなければすぐ始動できる）
            int frames = 0;
            while (!sim.CanActivateFurnace(presenter.PlayerIndex) && frames++ < MaxFrames)
            {
                yield return null;
            }

            Assert.IsTrue(sim.CanActivateFurnace(presenter.PlayerIndex), "炉を始動できない");
            yield return null;
            StringAssert.Contains("始動", presenter.FurnaceHud.ButtonLabel);
            var readyColor = presenter.FurnaceHud.ButtonColor;

            presenter.PlaybackSpeed = 1f;
            presenter.PressFurnace();
            // 0.5 秒（ゲーム内時間）以内に表示が切り替わる
            for (int i = 0; i < 15; i++) yield return null;
            Assert.AreNotEqual(FurnacePhase.Ready, me.FurnacePhase);
            Assert.AreNotEqual(readyColor, presenter.FurnaceHud.ButtonColor);

            // RiskZone では「解除！」表示
            frames = 0;
            while (me.FurnacePhase != FurnacePhase.ActiveRisk && (me.IsFurnaceActive || me.FurnacePhase == FurnacePhase.Ignition) && frames++ < MaxFrames) yield return null;
            if (me.FurnacePhase == FurnacePhase.ActiveRisk)
            {
                yield return null;
                StringAssert.Contains("解除！", presenter.FurnaceHud.ButtonLabel);
            }

            presenter.PressFurnace();
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(me.IsFurnaceActive, "解除できない");
        }

        [UnityTest]
        public IEnumerator 葉脈炉ボタンはタップでも始動と解除ができる()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            presenter.StartRace(0, 7);
            presenter.ConfirmPanel();
            yield return FinishPreheat(presenter);
            presenter.PlaybackSpeed = 4f;
            var sim = presenter.Simulator;
            var me = sim.Racers[presenter.PlayerIndex];
            int frames = 0;
            while (!sim.CanActivateFurnace(presenter.PlayerIndex) && frames++ < MaxFrames) yield return null;
            presenter.PlaybackSpeed = 1f;

            // 画面上のボタンの位置をタップしたときに、UI のレイキャストがボタンに届く（キーだけでなくタップで動く）
            var button = GameObject.Find("FurnaceButton");
            Assert.IsNotNull(button, "葉脈炉ボタンがない");
            Assert.IsTrue(Tap(button), "炉ボタンの位置をタップしてもボタンに届かない");
            for (int i = 0; i < 15; i++) yield return null;
            Assert.AreNotEqual(FurnacePhase.Ready, me.FurnacePhase, "タップで始動しない");

            frames = 0;
            while (me.FurnacePhase == FurnacePhase.Ignition && frames++ < MaxFrames) yield return null;
            Assert.IsTrue(Tap(button));
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(me.IsFurnaceActive, "タップで解除できない");
        }

        /// <summary>対象の中央をタップする（EventSystem のレイキャストで一番手前に当たったものへクリックを送る）。</summary>
        private static bool Tap(GameObject target)
        {
            var eventSystem = EventSystem.current;
            Assert.IsNotNull(eventSystem, "EventSystem がない");
            var rect = (RectTransform)target.transform;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var data = new PointerEventData(eventSystem) { position = (corners[0] + corners[2]) * 0.5f };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            eventSystem.RaycastAll(data, hits);
            if (hits.Count == 0) return false;
            var hit = hits[0].gameObject;
            if (hit != target && !hit.transform.IsChildOf(target.transform)) return false;
            data.pointerPressRaycast = hits[0];
            data.pointerCurrentRaycast = hits[0];
            ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerClickHandler);
            return true;
        }

        [UnityTest]
        public IEnumerator H03_Lostの可能性があるレースは危険度を確認してから始まる()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            int rapid = presenter.CourseIds.ToList().IndexOf("test_rapid");
            presenter.SetPlayerCondition(15, 80);
            presenter.StartRace(rapid, 1);
            Assert.IsTrue(presenter.IsWaitingRiskConfirm);
            Assert.AreEqual(RiskLevel.Extreme, presenter.Risk.Level);
            Assert.IsTrue(presenter.Hud.IsRiskPanelVisible);

            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(0, presenter.Simulator.Tick, "確認前にレースが始まっている");

            presenter.PressFurnace(); // Space と同じ操作で出走を確定
            yield return FinishPreheat(presenter);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.Greater(presenter.Simulator.Tick, 0);
            Assert.IsFalse(presenter.Hud.IsRiskPanelVisible);

            // 安全なコースと十分な耐久なら確認なしで始まる（危険度は表示する）
            int straight = presenter.CourseIds.ToList().IndexOf("test_straight");
            presenter.SetPlayerCondition(100, 0);
            presenter.StartRace(straight, 1);
            Assert.IsFalse(presenter.IsWaitingRiskConfirm);
            Assert.IsFalse(presenter.Risk.LostPossible);
            Assert.IsTrue(presenter.Hud.IsRiskPanelVisible);
            yield return FinishPreheat(presenter);
            for (int i = 0; i < 10; i++) yield return null;
            Assert.Greater(presenter.Simulator.Tick, 0);
        }

        [UnityTest]
        public IEnumerator 予熱は炉ボタン1回で止まり_ラインを超えると熱いままスタートする()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            int straight = presenter.CourseIds.ToList().IndexOf("test_straight");
            presenter.SetPlayerCondition(100, 0);
            presenter.StartRace(straight, 2);
            Assert.IsTrue(presenter.IsPreheatRising, "手動の炉なのに予熱ゲージが出ない");
            var me = presenter.Simulator.Racers[presenter.PlayerIndex];

            // ゲージが安全ラインを超えるまで待ってから、炉ボタンで止める
            int frames = 0;
            while (presenter.PreheatLevel <= me.PreheatSafeLine + 0.05 && frames++ < MaxFrames) yield return null;
            Assert.AreEqual(0, presenter.Simulator.Tick, "予熱の間にレースが始まっている");
            presenter.PressFurnace();
            Assert.IsFalse(presenter.IsPreheatRising, "1回押しても止まらない");
            Assert.AreEqual(FurnacePhase.Ready, me.FurnacePhase, "予熱を止める操作で炉が始動している");

            frames = 0;
            while (presenter.IsPreheating && frames++ < MaxFrames) yield return null;
            for (int i = 0; i < 5; i++) yield return null;
            Assert.Greater(presenter.Simulator.Tick, 0);
            Assert.IsTrue(me.IsHotStart, "ラインを超えたのに熱いままスタートしない");
        }

        [UnityTest]
        public IEnumerator 予熱は押さなければ3秒で自動で止まる()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            int straight = presenter.CourseIds.ToList().IndexOf("test_straight");
            presenter.SetPlayerCondition(100, 0);
            presenter.StartRace(straight, 2);
            // 1フレーム = 1/30 秒。3秒 + 結果表示 1.1 秒より少し長く待つ
            for (int i = 0; i < 140; i++) yield return null;
            Assert.IsFalse(presenter.IsPreheating);
            Assert.Greater(presenter.Simulator.Tick, 0);
            Assert.IsFalse(presenter.Simulator.Racers[presenter.PlayerIndex].IsHotStart, "押していないのに熱いまま");
        }

        [UnityTest]
        public IEnumerator おまかせ炉ならプレイヤーも炉を使う()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            presenter.AutoFurnace = true;
            presenter.StartRace(0, 9);
            presenter.ConfirmPanel();
            presenter.PlaybackSpeed = 8f;
            int frames = 0;
            while (!presenter.Simulator.IsFinished && frames++ < MaxFrames) yield return null;
            presenter.AutoFurnace = false;

            Assert.IsTrue(presenter.Simulator.Events.Any(e => e.EntrantIndex == presenter.PlayerIndex && e.Type == RaceEventType.FurnaceStart));
        }

        /// <summary>
        /// 目視確認用のスクリーンショット。環境変数 NAGARACE_SCREENSHOT_DIR が設定されている場合だけ保存する。
        /// （-nographics では描画されないため、通常のテスト実行ではスキップ）
        /// </summary>
        [UnityTest]
        public IEnumerator C06_引き上げると競走中止になりリザルトに出る()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            presenter.StartRace(0, 5);
            presenter.ConfirmPanel();
            yield return FinishPreheat(presenter);
            presenter.PlaybackSpeed = 2f;
            for (int i = 0; i < 90; i++) yield return null;

            var me = presenter.Simulator.Racers[presenter.PlayerIndex];
            Assume.That(!me.IsOut, "引き上げる前にレースから外れた");
            presenter.PullOutNow();
            int frames = 0;
            while (!presenter.Simulator.IsFinished && frames < MaxFrames)
            {
                yield return null;
                frames++;
            }

            Assert.IsTrue(me.IsPulledOut, "引き上げの入力で競走中止になる");
            for (int i = 0; i < 60; i++) yield return null;
            Assert.IsTrue(presenter.Hud.ResultView.IsVisible, "リザルトが出る");
            StringAssert.Contains("競走中止", presenter.Hud.ResultView.PlaceLabel);

            string dir = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_DIR");
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                Capture(presenter, Path.Combine(dir, "pullout_result.png"));
            }
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator スクリーンショットを保存する()
        {
            string dir = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.Ignore("NAGARACE_SCREENSHOT_DIR 未設定、またはグラフィックスなしのためスキップ");
            }

            Directory.CreateDirectory(dir);
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            // NAGARACE_SCREENSHOT_COURSES=kotogawa,minatooka のように絞れる（見た目の調整を早く回すため）
            string only = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_COURSES");
            for (int course = 0; course < presenter.CourseIds.Count; course++)
            {
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), presenter.CourseIds[course]) < 0) continue;
                presenter.StartRace(course, 3);
                yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_0_risk.png"));
                presenter.ConfirmPanel();
                presenter.PlaybackSpeed = 1f;
                for (int i = 0; i < 40 && presenter.IsPreheatRising; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_0b_preheat.png"));
                yield return FinishPreheat(presenter);
                for (int i = 0; i < 120; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1_start.png"));

                presenter.PlaybackSpeed = 4f;
                while (presenter.Simulator.Racers[presenter.PlayerIndex].Progress < 0.45) yield return null;
                presenter.PlaybackSpeed = 1f;
                for (int i = 0; i < 20; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_2_mid.png"));

                // 葉脈炉（始動できるまで進めて、RiskZone まで引っ張った瞬間を撮る）
                var me = presenter.Simulator.Racers[presenter.PlayerIndex];
                while (!presenter.Simulator.CanActivateFurnace(presenter.PlayerIndex) && !me.IsFinished)
                {
                    yield return null;
                }

                if (!me.IsFinished)
                {
                    presenter.PlaybackSpeed = 1f;
                    presenter.PressFurnace();
                    for (int i = 0; i < 40; i++) yield return null;
                    Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_2b_furnace.png"));
                    while (!me.IsOut && me.FurnacePhase != FurnacePhase.ActiveRisk && (me.IsFurnaceActive || me.FurnacePhase == FurnacePhase.Ignition)) yield return null;
                    for (int i = 0; i < 10; i++) yield return null;
                    Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_2c_overflow.png"));
                    presenter.PressFurnace();
                }

                presenter.CameraController.Mode = RaceCameraMode.WidePack;
                for (int i = 0; i < 60; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_3_wide.png"));
                presenter.CameraController.Mode = RaceCameraMode.PlayerFollow;

                presenter.PlaybackSpeed = 8f;
                while (!presenter.Simulator.IsFinished) yield return null;
                for (int i = 0; i < 90; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_4_result.png"));
            }
        }

        /// <summary>
        /// カメラの演出ショット（コーナー・見せ場・ラストスパート・ゴール）を、それぞれ初めて出たときに撮る（目視確認用）。
        /// 手動の炉では勝負所で横・前のショットを控えるので、おまかせ炉で走らせる。
        /// </summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator カメラショットのスクリーンショットを保存する()
        {
            string dir = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.Ignore("NAGARACE_SCREENSHOT_DIR 未設定、またはグラフィックスなしのためスキップ");
            }

            Directory.CreateDirectory(dir);
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            string only = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_COURSES");
            presenter.AutoFurnace = true;
            for (int course = 0; course < presenter.CourseIds.Count; course++)
            {
                string id = presenter.CourseIds[course];
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), id) < 0) continue;
                presenter.StartRace(course, 3);
                presenter.ConfirmPanel();
                presenter.PlaybackSpeed = 2f;
                var shot = presenter.CameraController.Shot;
                var taken = new System.Collections.Generic.HashSet<RaceShotKind>();
                int frames = 0;
                bool goalTaken = false;
                while (frames++ < 20000 && !(presenter.Simulator.Racers[presenter.PlayerIndex].IsFinished && goalTaken))
                {
                    yield return null;
                    var now = presenter.CameraController.Shot;
                    if (now != shot && !taken.Contains(now))
                    {
                        taken.Add(now);
                        // 切り替わった直後と、少し流れたところ
                        for (int i = 0; i < 8; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{id}_cam_{now}_a.png"));
                        for (int i = 0; i < 24; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{id}_cam_{now}_b.png"));
                        if (now == RaceShotKind.GoalSide || now == RaceShotKind.Finish) goalTaken = true;
                    }

                    shot = now;
                }

                TestContext.WriteLine($"{id}: 出たショット = {string.Join(", ", taken)}");
            }

            presenter.AutoFurnace = false;
        }

        /// <summary>
        /// 【Q-15】予熱ゲージを安全ラインの手前で止めて、スタートするまで待つ（おまかせ炉なら何もしない）。
        /// </summary>
        private static IEnumerator FinishPreheat(RacePresenter presenter)
        {
            double line = presenter.Simulator.Racers[presenter.PlayerIndex].PreheatSafeLine;
            int frames = 0;
            while (presenter.IsPreheatRising && frames++ < MaxFrames)
            {
                if (presenter.PreheatLevel >= line - 0.03) presenter.StopPreheat(pressed: true);
                yield return null;
            }

            frames = 0;
            while (presenter.IsPreheating && frames++ < MaxFrames) yield return null;
            Assert.IsFalse(presenter.IsPreheating, "予熱が終わらない");
        }

        private static bool IsInView(Camera camera, Vector3 world)
        {
            var viewport = camera.WorldToViewportPoint(world);
            return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        }

        /// <summary>カメラと HUD を RenderTexture へ描いて PNG 保存する（16:9 / 4:3 / 21:9）。</summary>
        private static void Capture(RacePresenter presenter, string path)
        {
            Capture(presenter, path, 1600, 900);
            if (!ScreenshotUtil.WideOnly)
            {
                Capture(presenter, path.Replace(".png", "_4x3.png"), 1440, 1080);
                Capture(presenter, path.Replace(".png", "_21x9.png"), 2100, 900);
            }

            ScreenshotUtil.Rescale();
        }

        private static void Capture(RacePresenter presenter, string path, int width, int height)
        {
            ScreenshotUtil.Render(presenter.RaceCamera, new[] { presenter.Hud.Canvas }, width, height, path);
        }
    }
}
