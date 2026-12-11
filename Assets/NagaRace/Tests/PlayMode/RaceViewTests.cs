using System;
using System.Collections;
using System.IO;
using System.Linq;
using NagaRace.Domain.Race;
using NagaRace.Presentation.Environment;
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
            // スタート前のファンファーレとカウントダウン（約6秒）は、動きを確かめるテストでは待たない（スクリーンショットのテストでは使う）
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            if (presenter != null) presenter.CountdownEnabled = false;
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

        [UnityTest]
        public IEnumerator 実況席の2人が前口上に合わせて動く()
        {
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            presenter.CountdownEnabled = true;
            presenter.StartRace(0, 3);
            presenter.ConfirmPanel();
            yield return null;
            var booth = Object.FindFirstObjectByType<CommentatorBooth>();
            if (booth == null) Assert.Ignore("実況席のモデル（env_commentary_booth）が一覧にないためスキップ");

            string dir = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_DIR");
            bool shots = !string.IsNullOrEmpty(dir) && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            if (shots) Directory.CreateDirectory(dir);

            bool announcer = false, analyst = false, boothShot = false, startShot = false;
            for (int i = 0; i < 400 && !(announcer && analyst && startShot); i++)
            {
                if (booth.ReactionAge >= 0f)
                {
                    if (booth.AnalystSpeaking) analyst = true;
                    else announcer = true;
                }

                if (presenter.IsBoothShot)
                {
                    boothShot = true;
                    // 解説が話し始めた少しあと（カメがかしげている）を撮る
                    if (shots && analyst && booth.ReactionAge > 0.4f && !File.Exists(Path.Combine(dir, "booth_intro.png")))
                    {
                        Capture(presenter, Path.Combine(dir, "booth_intro.png"));
                    }
                }
                else if (boothShot)
                {
                    startShot = true;
                }

                yield return null;
            }

            presenter.CountdownEnabled = false;
            Assert.IsTrue(boothShot, "前口上の始めに実況席を映す");
            Assert.IsTrue(startShot, "実況席のショットのあとはスタートの絵に戻る");
            Assert.IsTrue(announcer, "前口上で実況（カワウソ）が話す");
            Assert.IsTrue(analyst, "前口上で解説（カメ）が話す");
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
                // 古都川だけ進路を「自分で」にして、左右のボタンを写す（Q-16 改）。寄せの入力は送らない
                presenter.ManualSteer = presenter.CourseIds[course] == "kotogawa";
                // ファンファーレ・前口上・カウントダウンも写す
                presenter.CountdownEnabled = true;
                presenter.StartRace(course, 3);
                yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_0_risk.png"));
                presenter.ConfirmPanel();
                presenter.PlaybackSpeed = 1f;
                for (int i = 0; i < 40 && presenter.IsPreheatRising; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_0b_preheat.png"));
                yield return FinishPreheat(presenter);
                int wait = 0;
                while (!presenter.IsCountingDown && wait++ < 300) yield return null;
                for (int i = 0; i < 8; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_0c_countdown.png"));
                wait = 0;
                while (presenter.Simulator.Tick == 0 && wait++ < 300) yield return null;
                for (int i = 0; i < 4; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_0d_go.png"));
                presenter.CountdownEnabled = false;
                for (int i = 0; i < 120; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1_start.png"));

                presenter.PlaybackSpeed = 4f;
                // 広い淵（画面一杯の川幅）と、前方の加速の帯を、それぞれ初めて見えたときに撮る（04 §5.2）
                var runner = presenter.Simulator.Racers[presenter.PlayerIndex];
                bool wideShot = false, boostShot = false, hazardShot = false, boostHitShot = false, steerShot = false;
                bool blossomShot = false, mudShot = false, slipShot = false;
                int boostHits = runner.BoostPadHits;
                while (runner.Progress < 0.45)
                {
                    // 【2026-11-27】川に浮かぶ物（花いかだ・泥のにごり）が前に見えたとき、引き波に入ったとき
                    if (!blossomShot && runner.Segment.Flow.Hazards.Any(h => h.Kind == HazardKind.Blossom && h.Offset - runner.Offset > 8 && h.Offset - runner.Offset < 20))
                    {
                        blossomShot = true;
                        presenter.PlaybackSpeed = 1f;
                        for (int i = 0; i < 3; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1g_blossom_ahead.png"));
                        presenter.PlaybackSpeed = 4f;
                    }

                    if (!mudShot && runner.Segment.Flow.Hazards.Any(h => h.Kind == HazardKind.Mud && h.Offset - runner.Offset > 8 && h.Offset - runner.Offset < 22))
                    {
                        mudShot = true;
                        presenter.PlaybackSpeed = 1f;
                        for (int i = 0; i < 3; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1h_mud_ahead.png"));
                        presenter.PlaybackSpeed = 4f;
                    }

                    if (!slipShot && runner.InWake)
                    {
                        slipShot = true;
                        presenter.PlaybackSpeed = 1f;
                        for (int i = 0; i < 12; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1i_slipstream.png"));
                        presenter.PlaybackSpeed = 4f;
                    }

                    // 【2026-11-27】加速の帯に乗った直後（光の尾・火の粉・集中線）
                    if (!boostHitShot && runner.BoostPadHits > boostHits)
                    {
                        boostHitShot = true;
                        presenter.PlaybackSpeed = 1f;
                        for (int i = 0; i < 8; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1e_boost_hit.png"));
                        presenter.PlaybackSpeed = 4f;
                    }

                    // 【2026-11-27】進路「自分で」の川で、右へ寄せている途中（傾きと反対側のしぶき）
                    if (!steerShot && presenter.ManualSteer && runner.Progress > 0.3)
                    {
                        steerShot = true;
                        presenter.PlaybackSpeed = 1f;
                        presenter.TestSteer = runner.Lateral > 0.3 ? -1 : 1;
                        for (int i = 0; i < 40; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1f_steer.png"));
                        presenter.TestSteer = 0;
                        presenter.PlaybackSpeed = 4f;
                    }

                    if (!hazardShot && runner.Segment.Flow.Hazards.Any(h => h.Offset - runner.Offset > 10 && h.Offset - runner.Offset < 24))
                    {
                        hazardShot = true;
                        presenter.PlaybackSpeed = 1f;
                        for (int i = 0; i < 3; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1d_hazard_ahead.png"));
                        presenter.PlaybackSpeed = 4f;
                    }

                    if (!wideShot && runner.Segment.Width >= 30 && runner.Offset > 60)
                    {
                        wideShot = true;
                        presenter.PlaybackSpeed = 1f;
                        for (int i = 0; i < 10; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1b_wide_river.png"));
                        presenter.PlaybackSpeed = 4f;
                    }

                    if (!boostShot && runner.Segment.Flow.Boosts.Any(p => p.Offset - runner.Offset > 12 && p.Offset - runner.Offset < 28))
                    {
                        boostShot = true;
                        presenter.PlaybackSpeed = 1f;
                        for (int i = 0; i < 3; i++) yield return null;
                        Capture(presenter, Path.Combine(dir, $"{presenter.CourseIds[course]}_1c_boost_ahead.png"));
                        presenter.PlaybackSpeed = 4f;
                    }

                    yield return null;
                }

                presenter.ManualSteer = false;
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

                // 【2026-11-27】ゴールの先・スタートの手前の川（途切れずに続いているか）を、別のカメラで高い所から見下ろして撮る
                var geo = presenter.Geometry;
                var shot = new GameObject("BeyondShot").AddComponent<Camera>();
                shot.CopyFrom(presenter.RaceCamera);
                shot.farClipPlane = 3000f;
                shot.fieldOfView = 55f;
                var goal = geo.Center(1.0);
                shot.transform.position = goal - geo.Tangent(1.0) * 60f + Vector3.up * 90f;
                shot.transform.rotation = Quaternion.LookRotation(geo.BeyondCenter(geo.AfterLength * 0.5f) - shot.transform.position, Vector3.up);
                yield return null;
                ScreenshotUtil.Render(shot, new Canvas[0], 1600, 900, Path.Combine(dir, $"{presenter.CourseIds[course]}_5_beyond_goal.png"));
                var start = geo.Center(0.0);
                shot.transform.position = start + geo.Tangent(0.0) * 60f + Vector3.up * 90f;
                shot.transform.rotation = Quaternion.LookRotation(geo.BeyondCenter(-geo.BeforeLength * 0.5f) - shot.transform.position, Vector3.up);
                yield return null;
                ScreenshotUtil.Render(shot, new Canvas[0], 1600, 900, Path.Combine(dir, $"{presenter.CourseIds[course]}_5_before_start.png"));
                Object.Destroy(shot.gameObject);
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
        /// <summary>
        /// 【2026-11-27】時間帯（早朝・昼・夕方・夜）と天気（晴れ〜台風）の見た目。NAGARACE_SCREENSHOT_DIR があるときだけ撮る。
        /// NAGARACE_SKY_COURSE でコースを変えられる（既定 otomiyako）。
        /// </summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator 時間帯と天気のスクリーンショット()
        {
            string dir = Environment.GetEnvironmentVariable("NAGARACE_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.Ignore("NAGARACE_SCREENSHOT_DIR 未設定、またはグラフィックスなしのためスキップ");
            }

            Directory.CreateDirectory(dir);
            var presenter = Object.FindFirstObjectByType<RacePresenter>();
            string courseId = Environment.GetEnvironmentVariable("NAGARACE_SKY_COURSE");
            int course = Math.Max(0, presenter.CourseIds.ToList().IndexOf(string.IsNullOrEmpty(courseId) ? "otomiyako" : courseId));
            var shots = new (NagaRace.Domain.Tournament.TimeOfDay time, Weather weather)[]
            {
                (NagaRace.Domain.Tournament.TimeOfDay.Morning, Weather.Sunny),
                (NagaRace.Domain.Tournament.TimeOfDay.Day, Weather.Sunny),
                (NagaRace.Domain.Tournament.TimeOfDay.Evening, Weather.Sunny),
                (NagaRace.Domain.Tournament.TimeOfDay.Night, Weather.Sunny),
                (NagaRace.Domain.Tournament.TimeOfDay.Day, Weather.Cloudy),
                (NagaRace.Domain.Tournament.TimeOfDay.Day, Weather.Rain),
                (NagaRace.Domain.Tournament.TimeOfDay.Day, Weather.Wind),
                (NagaRace.Domain.Tournament.TimeOfDay.Day, Weather.Typhoon),
                (NagaRace.Domain.Tournament.TimeOfDay.Night, Weather.HeavyRain),
            };
            foreach (var (time, weather) in shots)
            {
                presenter.DebugTimeOfDay = time;
                presenter.DebugWeather = weather;
                presenter.CountdownEnabled = false;
                presenter.StartRace(course, 5);
                yield return null;
                presenter.ConfirmPanel();
                yield return FinishPreheat(presenter);
                presenter.PlaybackSpeed = 4f;
                var me = presenter.Simulator.Racers[presenter.PlayerIndex];
                // 台風などで途中で抜けることもあるので、抜けたら待たない（時間でも打ち切る）
                float waited = 0f;
                while (me.Progress < 0.2 && !me.IsFinished && !me.IsOut && waited < 60f)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                presenter.PlaybackSpeed = 1f;
                for (int i = 0; i < 30; i++) yield return null;
                Capture(presenter, Path.Combine(dir, $"sky_{time}_{weather}.png"));
            }

            presenter.DebugTimeOfDay = NagaRace.Domain.Tournament.TimeOfDay.Day;
            presenter.DebugWeather = Weather.Sunny;
        }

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
