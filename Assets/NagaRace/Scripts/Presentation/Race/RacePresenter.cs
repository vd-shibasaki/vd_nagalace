using System.Collections.Generic;
using NagaRace.Application.Game;
using NagaRace.Application.Race;
using NagaRace.Presentation.App;
using NagaRace.Presentation.Characters;
using NagaRace.Presentation.Environment;
using NagaRace.Domain.Balance;
using NagaRace.Domain.Characters;
using NagaRace.Domain.Race;
using NagaRace.Infrastructure.Config;
using NagaRace.Infrastructure.Data;
using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// Race シーンの Presenter（07 §7）。
    /// RaceSimulator を固定Tickで進め、Domain の RaceEvent を View（HUD・VFX・カメラ）へ変換する。
    /// ゲームルールは持たない。
    /// </summary>
    public sealed class RacePresenter : MonoBehaviour
    {
        private static readonly Color[] RacerColors =
        {
            new Color(0.92f, 0.28f, 0.20f),
            new Color(0.96f, 0.80f, 0.22f),
            new Color(0.40f, 0.78f, 0.36f),
            new Color(0.96f, 0.62f, 0.78f),
            new Color(0.62f, 0.42f, 0.22f),
            new Color(0.48f, 0.32f, 0.62f),
            new Color(0.30f, 0.66f, 0.88f),
            new Color(0.88f, 0.88f, 0.88f),
        };

        [Header("データ")]
        [SerializeField] private TextAsset _balanceJson;
        [SerializeField] private TextAsset _speciesJson;
        [SerializeField] private TextAsset[] _courseJsons;
        [SerializeField] private int _courseIndex;
        [SerializeField] private int _seed = 1;

        [Header("表示")]
        [SerializeField] private float _playbackSpeed = 1f;
        [SerializeField] private Camera _camera;
        [SerializeField] private Font _font;
        /// <summary>太字（HUD の数字・見出し）。NagaText 参照。</summary>
        [SerializeField] private Font _boldFont;
        [SerializeField] private Material _waterMaterial;
        [SerializeField] private Material _bankMaterial;
        [SerializeField] private Material _lineMaterial;
        [SerializeField] private Material _racerMaterial;
        [SerializeField] private Material _markerMaterial;
        [SerializeField] private Material _splashMaterial;
        /// <summary>空（スカイボックス）。06 §12。</summary>
        [SerializeField] private Material _skyMaterial;
        /// <summary>航跡・葉脈炉の光の輪（加算合成）。</summary>
        [SerializeField] private Material _glowMaterial;
        /// <summary>葉っぱの冠・舟（頂点カラー）。</summary>
        [SerializeField] private Material _leafMaterial;
        /// <summary>顔（表情テクスチャ）。</summary>
        [SerializeField] private Material _faceMaterial;
        /// <summary>種族ごとの見た目（顔・アイコン・色）。</summary>
        [SerializeField] private CharacterVisualCatalog _characters;
        /// <summary>UI 素材（パネル・ボタン・アイコン）。なければコードで描いた仮素材。</summary>
        [SerializeField] private UiArtCatalog _uiArt;
        /// <summary>背景モジュール（岩・木・鳥居・橋など）のモデル。なければコードで作った仮の形。</summary>
        [SerializeField] private NagaRace.Presentation.Environment.EnvironmentArtCatalog _environmentArt;
        [SerializeField] private RaceCourseGeometry.Settings _geometrySettings = new RaceCourseGeometry.Settings();
        [SerializeField] private bool _showDebugPanel = true;
        [SerializeField] private bool _autoFurnace;
        [Tooltip("デバッグレース: 進路を自分で操作する（Q-16 改）")]
        [SerializeField] private bool _manualSteer;
        [SerializeField] private AiStyle _playerAiStyle = AiStyle.Standard;
        [SerializeField] private int _playerDurability = 100;
        [SerializeField] private int _playerFatigue;
        [SerializeField] private float _riskBannerSeconds = 2.5f;

        private RunRaceUseCase _useCase;
        private BalanceConfig _balance;
        private JsonCourseRepository _courses;
        private List<string> _courseIds;
        private IReadOnlyList<SpeciesDefinition> _species;

        private RaceSimulator _simulator;
        private RaceCourseGeometry _geometry;

        /// <summary>今のコースの見た目の中心線（テスト・スクリーンショット用）。</summary>
        public RaceCourseGeometry Geometry => _geometry;

        /// <summary>景色だけを撮るときに HUD を隠す（テスト・スクリーンショット用）。</summary>
        public void HideHudForCapture(bool hide)
        {
            _hud.SetCanvasVisible(!hide);
        }
        private Transform _riverRoot;
        /// <summary>川辺の実況席（モデルがなければ null）。</summary>
        private CommentatorBooth _booth;
        private readonly List<RacerView> _views = new List<RacerView>();
        private RacerExpressionTracker _expressions;
        private Vector3[] _previousPositions;
        private Vector3[] _currentPositions;
        private Vector3[] _interpolated;
        /// <summary>ゴール後に止まるまでの距離（着順が決まるたびに少しずつ寄せる。急に飛ばないように）。</summary>
        private float[] _restDistances;
        private Vector3[] _previousForwards;
        private Vector3[] _currentForwards;
        private readonly List<Vector3> _packPositions = new List<Vector3>();
        private readonly List<RankingRow> _rows = new List<RankingRow>();
        private RaceHud _hud;
        private RaceVfxController _vfx;
        private RaceCameraController _cameraController;
        /// <summary>カメラの演出に渡すレースの様子（毎フレーム詰め直す。見た目だけに使う）。</summary>
        private readonly RaceCameraContext _cameraContext = new RaceCameraContext();
        private FurnaceHud _furnaceHud;
        private RaceInputController _input;
        private RiskReport _risk;
        private bool _waitingRiskConfirm;
        private float _riskBannerRemaining;
        private bool _lostShown;
        /// <summary>出走登録（Main シーン）から来たレース。null なら開発用のデバッグレース。</summary>
        private PreparedRace _gameRace;
        private bool _gameCompleted;
        private bool _waitingTutorial;
        private string _riskReasons;
        private readonly Dictionary<WhirlZone, GameObject> _whirlViews = new Dictionary<WhirlZone, GameObject>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private double _accumulator;
        private int _processedEvents;
        private RaceCommentator _commentator;
        private int _shownCommentary;
        private int _playerIndex;
        /// <summary>【Q-31】引き上げの長押しの秒数（実時間）。</summary>
        private float _pullHold;
        private bool _pullSent;
        /// <summary>【Q-16 改】最後に送った左右の寄せ（押した・離したときだけ送る）。</summary>
        private int _sentSteer;
        /// <summary>引き上げで早送りにする前の再生速度（次のレースで戻す）。負なら変えていない。</summary>
        private float _speedBeforePull = -1f;
        /// <summary>引き上げ・長押しに必要な秒数（04 §9.4: 誤操作防止の1秒）。</summary>
        private const float PullOutHoldSeconds = 1f;
        private bool _resultShown;
        private double _postFinishSeconds;

        // ---- 【Q-15】スタート前の予熱（03 §7, 04 §8.6） ----
        private enum PreheatPhase { None, Rising, Result }
        /// <summary>ゲージが満タンになるまでの秒（実時間）。終わりほど速く上がる。</summary>
        private const float PreheatFillSeconds = 2.0f;
        /// <summary>押さなければこの秒数で自動で止まる（押さなかった扱い）。</summary>
        private const float PreheatAutoStopSeconds = 3.0f;
        /// <summary>止めた結果を見せてからスタートするまでの秒。</summary>
        private const float PreheatResultSeconds = 1.1f;
        private PreheatGaugeView _preheatView;
        private PreheatPhase _preheatPhase;
        private float _preheatTime;
        private float _preheatLevel;
        private float _preheatResultRemaining;

        // ---- スタート前の演出（ファンファーレ・実況の前口上・カウントダウン） ----
        /// <summary>ファンファーレが鳴り終わるまで（カウントダウンはこのあと）。</summary>
        private const float FanfareSeconds = 3.2f;
        /// <summary>カウントダウン 3・2・1 の長さ（この後に GO でスタート）。</summary>
        private const float CountdownSeconds = 3f;
        /// <summary>前口上の1行を出しておく秒数。</summary>
        private const float IntroLineSeconds = 1.7f;
        /// <summary>前口上の始め（大会名と解説の紹介の2行）に実況席を映す秒数。</summary>
        private const float BoothShotSeconds = IntroLineSeconds * 2f - 0.1f;
        private const float BoothShotFov = 36f;
        private RaceAudio _audio;
        private CountdownView _countdownView;
        /// <summary>スタート前の演出を始めたか（パネルを閉じた最初のフレームで始める）。</summary>
        private bool _overtureStarted;
        private float _overtureTime;
        /// <summary>カウントダウン中の経過秒。負ならまだ始まっていない。</summary>
        private float _countdownTime = -1f;
        private int _countdownShown;
        private bool _raceStarted;
        private IReadOnlyList<CommentaryLine> _introLines;
        private int _introShown;
        private float _goVisible;
        private readonly Dictionary<int, GameObject> _itemViews = new Dictionary<int, GameObject>();

        /// <summary>スタート前のカウントダウンとファンファーレを使うか（テストで待ち時間を省くときは false）。</summary>
        public bool CountdownEnabled { get; set; } = true;

        /// <summary>カウントダウン中（3・2・1）。この間はレースを進めない。</summary>
        public bool IsCountingDown => _countdownTime >= 0f;

        /// <summary>今のカウントダウンの文字（テスト用）。</summary>
        public string CountdownLabel => _countdownView != null && _countdownView.IsVisible ? _countdownView.Label : string.Empty;

        public RaceSimulator Simulator => _simulator;

        /// <summary>【Q-15】予熱ゲージが出ている（ゲージが上がっている間、または結果の表示中）。</summary>
        public bool IsPreheating => _preheatPhase != PreheatPhase.None;
        /// <summary>予熱ゲージが上がっている（押して止められる）。</summary>
        public bool IsPreheatRising => _preheatPhase == PreheatPhase.Rising;
        /// <summary>今の予熱ゲージの高さ（0〜1）。</summary>
        public float PreheatLevel => _preheatLevel;
        public RaceHud Hud => _hud;
        public Camera RaceCamera => _camera;
        public int PlayerIndex => _playerIndex;
        public RaceCameraController CameraController => _cameraController;
        public FurnaceHud FurnaceHud => _furnaceHud;
        public RiskReport Risk => _risk;
        public bool IsWaitingRiskConfirm => _waitingRiskConfirm;

        /// <summary>出走前の説明・危険度の確認待ち（どちらかが出ている）。</summary>
        public bool IsWaitingPanel => _waitingRiskConfirm || _waitingTutorial;

        /// <summary>デバッグ・テスト用: 次のレースの自キャラの耐久と疲労。</summary>
        public void SetPlayerCondition(int durability, int fatigue)
        {
            _playerDurability = durability;
            _playerFatigue = fatigue;
        }

        public bool AutoFurnace
        {
            get => _autoFurnace;
            set => _autoFurnace = value;
        }

        /// <summary>デバッグレース: 進路を自分で操作する（次のレースから）。</summary>
        /// <summary>テスト・スクリーンショット用: 押していることにする左右の寄せ（-1 / 0 / +1）。</summary>
        public int TestSteer { get; set; }

        public bool ManualSteer
        {
            get => _manualSteer;
            set => _manualSteer = value;
        }

        public float PlaybackSpeed
        {
            get => _playbackSpeed;
            set => _playbackSpeed = Mathf.Max(0f, value);
        }

        /// <summary>補間後の自キャラのワールド座標。</summary>
        public Vector3 PlayerWorldPosition => _interpolated != null ? _interpolated[_playerIndex] : Vector3.zero;

        private void Awake()
        {
            if (_uiArt != null) UiSprites.Art = _uiArt;
            NagaRace.Presentation.Environment.EnvironmentArt.Catalog = _environmentArt;
            _balance = JsonBalanceParser.Parse(_balanceJson.text);
            _useCase = new RunRaceUseCase(new JsonBalanceRepository(_balanceJson.text));
            _species = new JsonSpeciesRepository(_speciesJson.text).GetAll();
            var texts = new List<string>();
            foreach (var asset in _courseJsons)
            {
                texts.Add(asset.text);
            }

            _courses = new JsonCourseRepository(texts);
            _courseIds = new List<string>(_courses.Ids);
            _courseIndex = Mathf.Clamp(_courseIndex, 0, _courseIds.Count - 1);

            _gameRace = GameServices.Instance?.PendingRace;
            if (_gameRace != null)
            {
                _showDebugPanel = false;
                _playbackSpeed = GameServices.Instance.Settings.PlaybackSpeed;
            }

            if (_boldFont != null) UiKit.BoldFont = _boldFont;
            if (UiKit.Font == null) UiKit.Font = _font;
            _hud = new GameObject("RaceHud").AddComponent<RaceHud>();
            _hud.transform.SetParent(transform, false);
            _hud.Build(_font, _gameRace != null ? _gameRace.Request.Entrants[0].Name : "アカネ", _balance.Race.EntrantCount);
            _vfx = new GameObject("RaceVfx").AddComponent<RaceVfxController>();
            _vfx.transform.SetParent(transform, false);
            _vfx.Build(_splashMaterial);
            _cameraController = gameObject.AddComponent<RaceCameraController>();
            _cameraController.SetCamera(_camera);

            _furnaceHud = _hud.gameObject.AddComponent<FurnaceHud>();
            _furnaceHud.Build(_hud.SafeRoot, _font);
            _furnaceHud.FurnacePressed += PressFurnace;
            _preheatView = new PreheatGaugeView(_hud.SafeRoot, _font);
            _countdownView = new CountdownView(_hud.SafeRoot, _boldFont != null ? _boldFont : _font);
            _audio = gameObject.AddComponent<RaceAudio>();
            _audio.Build();
            _input = gameObject.AddComponent<RaceInputController>();
            _input.FurnacePressed += PressFurnace;
            _hud.PanelClicked += ConfirmPanel;
            _hud.SpeedPressed += CycleSpeed;
            if (_gameRace != null) _hud.ShowGameControls(_playbackSpeed);
        }

        private void ShowRiskPanel()
        {
            _waitingRiskConfirm = _risk.LostPossible;
            _riskBannerRemaining = _waitingRiskConfirm ? 0f : _riskBannerSeconds;
            _hud.ShowRisk(_risk.Label, _riskReasons, RiskColor(_risk.Level), _waitingRiskConfirm);
        }

        /// <summary>再生速度 x1 → x2 → x4。本番のレースでも見ているだけの時間を短くできる。</summary>
        public void CycleSpeed()
        {
            _playbackSpeed = _playbackSpeed >= 4f ? 1f : _playbackSpeed * 2f;
            if (_gameRace != null)
            {
                GameServices.Instance.Settings.PlaybackSpeed = _playbackSpeed;
                _hud.ShowGameControls(_playbackSpeed);
            }
        }

        /// <summary>説明・危険度の確認・ロスト画面のスキップ。</summary>
        public void ConfirmPanel()
        {
            if (_waitingTutorial)
            {
                _waitingTutorial = false;
                ShowRiskPanel();
            }
            else if (_waitingRiskConfirm)
            {
                _waitingRiskConfirm = false;
                _hud.HideRisk();
            }
            else if (_hud.IsLostPanelVisible)
            {
                // 「思い出アルバムへ」: MVP ではアルバム画面が Phase2 のため、通常のリザルトを表示する
                _hud.HideLost();
                ShowResult();
            }
        }

        /// <summary>葉脈炉ボタン。待機中なら始動、稼働中なら解除（「いつ始動し、いつ止めるか」だけを操作する）。</summary>
        public void PressFurnace()
        {
            if (_waitingRiskConfirm || _waitingTutorial || _hud.IsLostPanelVisible)
            {
                ConfirmPanel();
                return;
            }

            if (_gameRace != null && _resultShown && !_hud.IsLostPanelVisible)
            {
                CompleteGameRace();
                return;
            }

            // 【Q-15】予熱: 炉ボタンを1回押して止める（連打・押す速さは関係ない）
            if (_preheatPhase == PreheatPhase.Rising)
            {
                StopPreheat(pressed: true);
                return;
            }

            if (_preheatPhase == PreheatPhase.Result) return;
            // スタート前（ファンファーレ・カウントダウン）は炉を始動しない（フライングさせない）
            if (!_raceStarted) return;

            if (_simulator == null || _simulator.IsFinished) return;
            var me = _simulator.Racers[_playerIndex];
            if (me.IsFinished) return;
            bool running = me.IsFurnaceActive || me.FurnacePhase == FurnacePhase.Ignition;
            _simulator.SubmitInput(_playerIndex, running ? RaceInputType.FurnaceRelease : RaceInputType.FurnaceActivate);
        }

        private void Start()
        {
            StartRace();
        }

        public IReadOnlyList<string> CourseIds => _courseIds;

        /// <summary>【2026-11-27】デバッグレース（Race シーン単独）の時間帯と天気。大会のレースでは大会と当日の天気を使う。</summary>
        public NagaRace.Domain.Tournament.TimeOfDay DebugTimeOfDay { get; set; } = NagaRace.Domain.Tournament.TimeOfDay.Day;
        public Weather DebugWeather { get; set; } = Weather.Sunny;

        /// <summary>今のレースの時間帯（見た目だけ）。</summary>
        public NagaRace.Domain.Tournament.TimeOfDay CurrentTimeOfDay => _gameRace?.Tournament != null ? _gameRace.Tournament.TimeOfDay : DebugTimeOfDay;

        /// <summary>コースと Seed を指定してレースを始め直す（デバッグ・テスト用）。</summary>
        public void StartRace(int courseIndex, int seed)
        {
            _courseIndex = Mathf.Clamp(courseIndex, 0, _courseIds.Count - 1);
            _seed = seed;
            StartRace();
        }

        public bool IsGameRace => _gameRace != null;

        public void StartRace()
        {
            RaceCourse course;
            List<RaceEntrant> entrants;
            RaceConditions conditions;
            ulong seed;
            if (_gameRace != null)
            {
                course = _gameRace.Request.Course;
                entrants = new List<RaceEntrant>(_gameRace.Request.Entrants);
                conditions = _gameRace.Request.Conditions;
                seed = _gameRace.Request.Seed;
            }
            else
            {
                // 開発用のデバッグレース（Race シーンを単独で開いたとき）
                course = _courses.Get(_courseIds[_courseIndex]);
                entrants = new List<RaceEntrant>
                {
                    new RaceEntrant("player", "アカネ", "maple", new CharacterStats(65, 70, 50, 50, 50, 60),
                        personality: Personality.Gambler, aiStyle: _playerAiStyle, furnace: new FurnaceStats(70, 60, 50, 50, 45),
                        isPlayer: true, durability: _playerDurability, autoFurnace: _autoFurnace, fatigue: _playerFatigue).WithManualSteer(_manualSteer),
                };
                entrants.AddRange(NpcFactory.Generate(new NpcSpec(_species, statOffset: 4), 2026UL, _balance.Race.EntrantCount - 1));
                conditions = DebugWeather == Weather.Sunny ? RaceConditions.Default
                    : new RaceConditions(DebugWeather, DebugWeather == Weather.HeavyRain || DebugWeather == Weather.Typhoon ? WaterLevel.High : WaterLevel.Normal);
                seed = (ulong)_seed;
            }

            _simulator = _useCase.Start(new RaceRequest(course, entrants, conditions, seed));
            _playerIndex = 0;
            _accumulator = 0;
            _processedEvents = 0;
            _commentator = new RaceCommentator(_simulator, _playerIndex);
            _shownCommentary = 0;
            _hud.ClearCommentary();
            _resultShown = false;
            _lostShown = false;
            _pullHold = 0f;
            _pullSent = false;
            _sentSteer = 0;
            if (_speedBeforePull >= 0f) _playbackSpeed = _speedBeforePull;
            _speedBeforePull = -1f;
            _postFinishSeconds = 0;
            _hud.HideLost();
            _hud.ClearNotices();
            _overtureStarted = !CountdownEnabled;
            _overtureTime = 0f;
            _countdownTime = -1f;
            _countdownShown = 0;
            _raceStarted = !CountdownEnabled;
            _goVisible = 0f;
            _introShown = 0;
            _countdownView.Hide();
            _audio.StopAll();
            foreach (var view in _itemViews.Values) Destroy(view);
            _itemViews.Clear();
            string raceName = _gameRace != null ? _gameRace.Tournament.Name : course.Name;
            _introLines = _commentator.Intro(raceName);

            // 【Q-15】手動の炉なら、スタート前に予熱する（おまかせ炉は AI が作戦どおりに止める）
            var playerState = _simulator.Racers[_playerIndex];
            _preheatPhase = playerState.AutoControl ? PreheatPhase.None : PreheatPhase.Rising;
            _preheatTime = 0f;
            _preheatLevel = 0f;
            _preheatResultRemaining = 0f;
            if (_preheatPhase == PreheatPhase.Rising) _preheatView.Show((float)playerState.PreheatSafeLine, playerState.Entrant.Name);
            else _preheatView.Hide();

            // 出走前の危険度（H-03）。Lost の可能性があるレースは確認してから始める
            _risk = RiskAssessment.Evaluate(course, conditions, entrants[0], _balance);
            _riskReasons = _risk.Reasons.Count > 0 ? string.Join(" / ", _risk.Reasons) : "特に問題なし";
            string tutorial = _gameRace != null ? Tutorial.Consume(Tutorial.Race) : null;
            if (tutorial != null)
            {
                // 初めてのレース: 先に操作の説明、閉じたら危険度
                _waitingTutorial = true;
                _waitingRiskConfirm = false;
                _riskBannerRemaining = 0f;
                _hud.ShowInfo(tutorial);
            }
            else
            {
                _waitingTutorial = false;
                ShowRiskPanel();
            }
            _cameraController.Mode = RaceCameraMode.PlayerFollow;
            _hud.HideResult();

            BuildCourse(course, conditions);
            BuildRacers();
            UpdateHud();
            _cameraController.Snap(BuildCameraContext());
        }

        private void BuildCourse(RaceCourse course, RaceConditions conditions)
        {
            foreach (var view in _whirlViews.Values) Destroy(view);
            _whirlViews.Clear();
            if (_riverRoot != null) Destroy(_riverRoot.gameObject);
            _geometry = new RaceCourseGeometry(course, _geometrySettings);
            // 川・地形・草木・岩・遠景（06 §12〜13）。水面は流れの地図をそのまま見せる（04 §5.2）
            var flow = new FlowField(_balance, conditions);
            _riverRoot = RiverEnvironmentBuilder.Build(_geometry, flow, _waterMaterial, _bankMaterial, _lineMaterial, _glowMaterial);
            _booth = _riverRoot.GetComponentInChildren<CommentatorBooth>();
            SceneAtmosphere.Apply(_camera, _skyMaterial);
            // 【2026-11-27】大会の時間帯と当日の天気（空・光・霧・色調、雨と舞う葉）
            RaceSkyLook.Apply(_camera, _skyMaterial, CurrentTimeOfDay, conditions.Weather, _splashMaterial);

            // ミニマップはコースごとに描き直す
            foreach (Transform child in _hud.MinimapRoot)
            {
                Destroy(child.gameObject);
            }

            var colors = new List<Color>();
            for (int i = 0; i < _balance.Race.EntrantCount; i++)
            {
                colors.Add(RacerColor(i));
            }

            string playerName = _simulator != null ? _simulator.Racers[_playerIndex].Entrant.Name : null;
            var icons = new List<Sprite>();
            for (int i = 0; i < _balance.Race.EntrantCount; i++) icons.Add(LookOf(i)?.Icon);
            _hud.SetMinimap(new MinimapView(_hud.MinimapRoot, _geometry, colors, _playerIndex, _font, playerName, icons));
        }

        /// <summary>勝負所・悪所に入ったときの吹き出し（どこで葉脈炉を使うかの手がかり。04 §8.6）。</summary>
        private void ShowZoneHint(FlowSegment segment)
        {
            var me = _simulator.Racers[_playerIndex];
            if (segment.FurnaceZone == FurnaceZone.Prime)
            {
                if (me.FurnacePhase == FurnacePhase.Ready && me.BudgetRemainingSeconds > 0.5) _hud.ShowHint("ここで加速だ！");
                else if (me.IsFurnaceActive) _hud.ShowHint("いい流れ！");
            }
            else if (segment.FurnaceZone == FurnaceZone.Poor && me.IsFurnaceActive)
            {
                _hud.ShowHint("ここは効きが悪い…");
            }
        }

        /// <summary>出走者の見た目（種族と個体 id で決まる）。カタログがなければ null。</summary>
        public CharacterLook LookOf(int index)
        {
            if (_characters == null || _simulator == null || index < 0 || index >= _simulator.Racers.Count) return null;
            var entrant = _simulator.Racers[index].Entrant;
            return _characters.Find(entrant.SpeciesId, entrant.Id);
        }

        /// <summary>UI（順位表・ミニマップ）で使う出走者の色。見た目があれば葉っぱの色。</summary>
        private Color RacerColor(int index)
        {
            if (index >= 0 && index < _views.Count) return _views[index].Color;
            var look = LookOf(index);
            if (look == null) return RacerColors[index % RacerColors.Length];
            var entrant = _simulator.Racers[index].Entrant;
            return CharacterRig.LeafColorOf(look.Leaf, entrant.Appearance, entrant.MutationId);
        }

        private void BuildRacers()
        {
            foreach (var view in _views)
            {
                Destroy(view.gameObject);
            }

            _views.Clear();
            int count = _simulator.Racers.Count;
            _previousPositions = new Vector3[count];
            _currentPositions = new Vector3[count];
            _interpolated = new Vector3[count];
            _restDistances = new float[count];
            for (int i = 0; i < count; i++) _restDistances[i] = -1f;
            _previousForwards = new Vector3[count];
            _currentForwards = new Vector3[count];
            var materials = new CharacterMaterials(_racerMaterial, _leafMaterial, _faceMaterial, _characters);
            for (int i = 0; i < count; i++)
            {
                var racer = _simulator.Racers[i];
                var view = RacerView.Create($"Racer {i} {racer.Entrant.Name}", LookOf(i), RacerColors[i % RacerColors.Length],
                    racer.Entrant.IsPlayer, materials, _markerMaterial, i, _glowMaterial, racer.Entrant.Appearance, racer.Entrant.MutationId, _splashMaterial);
                if (view.Rig != null)
                {
                    view.Rig.SetCamera(_camera);
                    // レース中は進行方向を向いたまま（カメラからは後ろ姿）。体勢を崩す・ぶつかると舟ごと回って顔が見える
                    view.Rig.FaceCameraAmount = 0f;
                }

                _views.Add(view);
            }

            _expressions = new RacerExpressionTracker(count);

            Capture(_previousPositions, _previousForwards);
            Capture(_currentPositions, _currentForwards);
            ApplyPoses(1f);
        }

        private void Update()
        {
            if (_simulator == null) return;

            if (_waitingRiskConfirm || _waitingTutorial)
            {
                UpdateHud();
                UpdateCamera();
                return;
            }

            if (_riskBannerRemaining > 0f)
            {
                _riskBannerRemaining -= Time.deltaTime;
                if (_riskBannerRemaining <= 0f) _hud.HideRisk();
            }

            // スタート前の演出: ファンファーレと前口上（予熱ゲージと同時に進む）
            if (!_overtureStarted)
            {
                _overtureStarted = true;
                _audio.PlayFanfare();
                _audio.PlayCheer(0.6f);
            }

            if (!_raceStarted) UpdateOverture(Time.deltaTime);

            if (_preheatPhase != PreheatPhase.None)
            {
                // スタート前なのでレースは進めない（予熱は最初の Step の前の入力だけが有効: 04 §8.6）
                UpdatePreheat(Time.deltaTime);
                UpdateHud();
                UpdateCamera();
                return;
            }

            if (!_raceStarted)
            {
                // 3・2・1・GO!（ファンファーレが鳴り終わってから）
                UpdateCountdown(Time.deltaTime);
                if (!_raceStarted)
                {
                    UpdateHud();
                    UpdateCamera();
                    return;
                }
            }

            if (_goVisible > 0f)
            {
                _goVisible -= Time.deltaTime;
                _countdownView.Tick(Time.deltaTime);
                if (_goVisible <= 0f) _countdownView.Hide();
            }

            UpdateSteer();

            // PlaybackScale: 接戦のゴール前のスロー（見た目の再生を遅くするだけ。固定 Tick なので結果は変わらない）
            _accumulator += Time.deltaTime * _playbackSpeed * _cameraController.PlaybackScale;
            while (_accumulator >= _simulator.DeltaTime && !_simulator.IsFinished)
            {
                _accumulator -= _simulator.DeltaTime;
                System.Array.Copy(_currentPositions, _previousPositions, _currentPositions.Length);
                System.Array.Copy(_currentForwards, _previousForwards, _currentForwards.Length);
                _simulator.Step();
                Capture(_currentPositions, _currentForwards);
                ProcessEvents();
            }

            float alpha = _simulator.IsFinished ? 1f : (float)(_accumulator / _simulator.DeltaTime);
            ApplyPoses(alpha);
            SyncWhirlViews();
            SyncDroppedItems();
            UpdateHud();
            UpdateCamera();

            if (_simulator.IsFinished)
            {
                // 全員ゴール後もゴール後の流れを見せるため、見た目の時間だけ進める
                _postFinishSeconds += Time.deltaTime * _playbackSpeed;
                Capture(_currentPositions, _currentForwards, _postFinishSeconds);
                ApplyPoses(1f);
                var me = _simulator.Racers[_playerIndex];
                if (me.IsLost && !_lostShown)
                {
                    _lostShown = true;
                    _resultShown = true;
                    ShowLost(me);
                }
                else if (!_resultShown)
                {
                    ShowResult();
                }
            }
        }

        /// <summary>前口上（実況と解説の掛け合い）を順に出す。カウントダウンが始まったら止める。</summary>
        private void UpdateOverture(float deltaTime)
        {
            _overtureTime += deltaTime;
            if (_introLines == null || IsCountingDown) return;
            while (_introShown < _introLines.Count && _overtureTime >= _introShown * IntroLineSeconds)
            {
                var line = _introLines[_introShown++];
                ShowCommentary(line);
            }
        }

        /// <summary>実況を HUD に出し、実況席の2人を話し手と表情に合わせて動かす。</summary>
        private void ShowCommentary(CommentaryLine line)
        {
            _hud.ShowCommentary(Highlight(line), line.AboutPlayer, line.Speaker, line.LineId);
            if (_booth != null) _booth.React(line.Speaker == CommentarySpeaker.Analyst, CommentatorPortraits.MoodOf(line.Speaker, line.LineId));
        }

        /// <summary>
        /// 【2026-11-27】実況を読みやすくする: 自キャラの名前は金、ほかの葉っぱは水色、出来事の言葉は色分け
        /// （加速 = 黄 / ぶつかる・絡まる = 赤 / 葉脈炉 = 橙）。自キャラの話には、いまの順位を小さく添える。
        /// </summary>
        private string Highlight(CommentaryLine line)
        {
            string text = line.Text;
            if (_simulator == null) return text;
            var racers = _simulator.Racers;
            // 長い名前から先に置き換える（短い名前が長い名前の一部のときに崩れないように）
            var order = new List<int>();
            for (int i = 0; i < racers.Count; i++) order.Add(i);
            order.Sort((x, y) => racers[y].Entrant.Name.Length.CompareTo(racers[x].Entrant.Name.Length));
            var marks = new Dictionary<string, string>();
            foreach (int i in order)
            {
                string name = racers[i].Entrant.Name;
                if (string.IsNullOrEmpty(name) || !text.Contains(name)) continue;
                string mark = "\u0001" + i + "\u0002";
                marks[mark] = i == _playerIndex ? $"<color=#ffc94a><b>{name}</b></color>" : $"<color=#a8dcff><b>{name}</b></color>";
                text = text.Replace(name, mark);
            }

            foreach (var (word, color) in CommentaryWords)
            {
                if (text.Contains(word)) text = text.Replace(word, $"<color={color}>{word}</color>");
            }

            foreach (var pair in marks) text = text.Replace(pair.Key, pair.Value);
            if (line.AboutPlayer && _playerIndex >= 0 && _playerIndex < racers.Count && !text.Contains("番手") && !text.Contains("着"))
            {
                text += $"  <size=24><color=#ffe08a>［いま{racers[_playerIndex].Rank}番手］</color></size>";
            }

            return text;
        }

        private static readonly (string word, string color)[] CommentaryWords =
        {
            ("加速の帯", "#ffd75e"), ("流心", "#ffd75e"), ("ダッシュ", "#ffd75e"), ("スリップストリーム", "#9fe3ff"), ("花いかだ", "#ffb3d1"),
            ("岩", "#ff9a85"), ("流木", "#ff9a85"), ("水草", "#ff9a85"), ("渦", "#ff9a85"), ("接触", "#ff9a85"), ("いが", "#ff9a85"), ("よどみ", "#ff9a85"), ("泥のにごり", "#d9a66b"),
            ("葉脈炉", "#ffb15e"), ("OVER FLOW", "#ff6b5e"),
            ("最終直線", "#fff1a8"), ("先頭", "#fff1a8"),
        };

        /// <summary>カウントダウン（実時間）。ファンファーレが終わってから 3・2・1、そのあと GO でスタートする。</summary>
        private void UpdateCountdown(float deltaTime)
        {
            if (_countdownTime < 0f)
            {
                if (_overtureTime < FanfareSeconds) return;
                _countdownTime = 0f;
                _countdownShown = 0;
            }
            else
            {
                _countdownTime += deltaTime;
            }

            int step = Mathf.FloorToInt(_countdownTime) + 1;
            if (step > _countdownShown && step <= 3)
            {
                _countdownShown = step;
                _countdownView.Show(4 - step);
                _audio.PlayCountBeep();
            }

            _countdownView.Tick(deltaTime);
            if (_countdownTime < CountdownSeconds) return;

            // GO!
            _countdownTime = -1f;
            _raceStarted = true;
            _countdownView.Show(0);
            _goVisible = 0.9f;
            _audio.PlayGo();
            _audio.PlayCheer(1f);
            _cameraController.Punch(0.3f);
        }

        /// <summary>予熱ゲージを進める（実時間。再生倍率は掛けない: 倍速でもタイミングの難しさを変えない）。</summary>
        private void UpdatePreheat(float deltaTime)
        {
            if (_preheatPhase == PreheatPhase.Rising)
            {
                _preheatTime += deltaTime;
                // 終わりほど速く上がる（安全ラインの手前で止める判断に緊張感を出す）
                _preheatLevel = Mathf.Pow(Mathf.Clamp01(_preheatTime / PreheatFillSeconds), 1.25f);
                _preheatView.SetLevel(_preheatLevel);
                if (_preheatTime >= PreheatAutoStopSeconds) StopPreheat(pressed: false);
                return;
            }

            _preheatView.SetLevel(_preheatLevel);
            _preheatResultRemaining -= deltaTime;
            if (_preheatResultRemaining <= 0f)
            {
                _preheatPhase = PreheatPhase.None;
                _preheatView.Hide();
            }
        }

        /// <summary>予熱ゲージを止める。押さなかったときは入力を送らない（Domain が「押さなかった」倍率を使う）。</summary>
        public void StopPreheat(bool pressed)
        {
            if (_preheatPhase != PreheatPhase.Rising) return;
            if (pressed) _simulator.SubmitPreheat(_playerIndex, _preheatLevel);
            _preheatView.ShowResult(_preheatLevel, pressed);
            _preheatPhase = PreheatPhase.Result;
            _preheatResultRemaining = PreheatResultSeconds;
        }

        private void Capture(Vector3[] positions, Vector3[] forwards, double extraSeconds = 0)
        {
            float racerWidth = (float)_balance.Lane.RacerWidthMeters;
            for (int i = 0; i < _simulator.Racers.Count; i++)
            {
                var racer = _simulator.Racers[i];
                double sinceFinish = racer.IsFinished ? _simulator.ElapsedSeconds + extraSeconds - racer.FinishTimeSeconds : 0;
                float rest = RestDistance(racer);
                // 初回はそのまま、以後は1回あたり 0.3m まで寄せる（自キャラのゴールで並びが変わっても滑らかに動く）
                _restDistances[i] = _restDistances[i] < 0f ? rest : Mathf.MoveTowards(_restDistances[i], rest, 0.3f);
                positions[i] = _geometry.RacerPosition(racer, racerWidth, sinceFinish, _restDistances[i]);
                forwards[i] = _geometry.Tangent(racer.Progress);
            }
        }

        /// <summary>ゴール後に自キャラが止まる位置（ゴール線から m）。</summary>
        private const float PlayerRestDistance = 30f;
        /// <summary>ゴール後に止まった葉っぱの前後の間隔（m）。体の長さ＋すき間。</summary>
        private const float RestSpacing = 3.4f;
        /// <summary>自キャラより先にゴールした葉っぱは、リザルトのカメラ（自キャラの 5.2m 前）より先に止める。</summary>
        private const float RestAheadOfCamera = 9f;
        /// <summary>自キャラより後にゴールした葉っぱは、リザルトで自キャラのすぐ後ろに重なって見えないよう少し離して止める。</summary>
        private const float RestBehindPlayer = 6f;

        /// <summary>
        /// ゴール後に止まるまでに流れる距離。着順で前後に並べ、止まった後に重ならないようにする。
        /// 自キャラより先着の葉っぱはリザルトのカメラの向こうへ、後着の葉っぱは自キャラの後ろへ並ぶ（リザルトで自キャラに重ならない）。
        /// </summary>
        private float RestDistance(RacerState racer)
        {
            var player = _simulator.Racers[_playerIndex];
            if (!player.IsFinished)
            {
                // 自キャラがゴールしていない（リタイア・引き上げ）: 着順どおりに並べるだけ
                return PlayerRestDistance + (_simulator.Racers.Count - racer.Rank) * RestSpacing;
            }

            int diff = racer.Rank - player.Rank;
            if (diff == 0) return PlayerRestDistance;
            if (diff < 0) return PlayerRestDistance + RestAheadOfCamera + (-diff - 1) * RestSpacing;
            return Mathf.Max(0f, PlayerRestDistance - RestBehindPlayer - (diff - 1) * RestSpacing);
        }

        private void ApplyPoses(float alpha)
        {
            for (int i = 0; i < _views.Count; i++)
            {
                _interpolated[i] = Vector3.Lerp(_previousPositions[i], _currentPositions[i], alpha);
                _views[i].SetPose(_interpolated[i], Vector3.Slerp(_previousForwards[i], _currentForwards[i], alpha));
            }
        }

        private void UpdateCamera()
        {
            var player = _simulator.Racers[_playerIndex];
            if (player.IsFinished && _cameraController.Mode == RaceCameraMode.PlayerFollow)
            {
                _cameraController.Mode = RaceCameraMode.Finish;
            }

            // カメラの追従はレース時間（倍速再生でも自キャラを見失わないように）、ショットの保持・切替は実時間
            float cameraDelta = Time.deltaTime * Mathf.Max(1f, _playbackSpeed) * _cameraController.PlaybackScale;
            _cameraController.UpdateCamera(BuildCameraContext(), cameraDelta, Time.deltaTime);
            ApplyBoothShot();
            if (_camera != null)
            {
                // 実況席のショットの間は、自キャラの名札を出さない（z を負にすると隠れる）
                _hud.UpdatePlayerLabel(IsBoothShot ? new Vector3(0f, 0f, -1f) : _camera.WorldToScreenPoint(_interpolated[_playerIndex] + Vector3.up * 2.5f));
            }
        }

        /// <summary>今、前口上の始めの実況席のショットを映しているか。</summary>
        public bool IsBoothShot => _booth != null && _camera != null && CountdownEnabled && _overtureStarted && !_raceStarted && !IsCountingDown
                                   && _overtureTime < BoothShotSeconds;

        /// <summary>前口上の始めは、実況席の2人を映す（レースのカメラの上書き。時間が過ぎたらスタートの絵に切り替わる）。</summary>
        private void ApplyBoothShot()
        {
            if (!IsBoothShot) return;
            _booth.GetShot(_overtureTime / BoothShotSeconds, out var position, out var lookAt);
            _camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position, Vector3.up));
            _camera.fieldOfView = BoothShotFov;
        }

        /// <summary>
        /// カメラの演出に必要なレースの様子を詰める（進行度・区間・相手との差・葉脈炉の判断中か）。
        /// 演出の判断はカメラ側で行い、シミュレーションの状態は読むだけ。
        /// </summary>
        private RaceCameraContext BuildCameraContext()
        {
            var player = _simulator.Racers[_playerIndex];
            _packPositions.Clear();
            for (int i = 0; i < _simulator.Racers.Count; i++)
            {
                if (!_simulator.Racers[i].IsFinished) _packPositions.Add(_interpolated[i]);
            }

            // 一番近い相手（ラストスパートの競り合い・ゴール前のスロー）
            double distance = _simulator.Course.Distance;
            int rival = -1;
            double rivalGap = 0;
            for (int i = 0; i < _simulator.Racers.Count; i++)
            {
                var r = _simulator.Racers[i];
                if (i == _playerIndex || r.IsOut) continue;
                double gap = (r.Progress - player.Progress) * distance;
                if (rival < 0 || System.Math.Abs(gap) < System.Math.Abs(rivalGap))
                {
                    rival = i;
                    rivalGap = gap;
                }
            }

            // 葉脈炉の判断中: 勝負所で始動できる（ぴったり始動を狙う）・立ち上がり中・稼働中（止めどきを見る）。おまかせ炉なら判断しない
            bool attention = !player.IsOut && !player.AutoControl
                && (player.FurnacePhase == FurnacePhase.Ignition || player.IsFurnaceActive
                    || (player.Segment != null && player.Segment.FurnaceZone == FurnaceZone.Prime && _simulator.CanActivateFurnace(_playerIndex)));

            var goal = _simulator.Course.GoalSegment;
            var c = _cameraContext;
            c.Geometry = _geometry;
            c.Segment = player.Segment;
            c.SegmentOffset = (float)player.Offset;
            c.Progress = (float)player.Progress;
            c.CourseLength = (float)distance;
            c.PlayerPosition = _interpolated[_playerIndex];
            c.PlayerForward = _currentForwards[_playerIndex];
            c.PlayerSpeed = (float)player.CurrentSpeed;
            c.HasStarted = _simulator.Tick > 0 && !IsWaitingPanel;
            c.RaceSeconds = (float)_simulator.ElapsedSeconds;
            c.PlayerOut = player.IsOut;
            c.FurnaceAttention = attention;
            c.HasRival = rival >= 0;
            c.RivalPosition = rival >= 0 ? _interpolated[rival] : _interpolated[_playerIndex];
            c.RivalGapMeters = (float)rivalGap;
            c.PackPositions = _packPositions;
            c.GoalPosition = _geometry.Point(goal, goal.Length, 0f);
            c.PlaybackSpeed = _playbackSpeed;
            return c;
        }

        /// <summary>
        /// 【Q-16 改】進路を「自分で」操作しているときの左右の寄せ（キー・ゲームパッド・画面のボタン）。
        /// 押した・離したときだけ入力を送る（Tick 番号付きで記録され、同じ入力なら同じレースになる）。
        /// </summary>
        private void UpdateSteer()
        {
            var me = _simulator.Racers[_playerIndex];
            bool active = me.ManualSteer && !me.IsOut && !_simulator.IsFinished;
            _hud.SetSteerVisible(active);
            if (!active) return;
            int dir = _input != null ? _input.SteerDirection : 0;
            if (dir == 0) dir = _hud.SteerHeld;
            if (dir == 0) dir = TestSteer;
            if (dir == _sentSteer) return;
            _simulator.SubmitInput(_playerIndex, RaceInputType.Steer, dir);
            _sentSteer = dir;
        }

        /// <summary>
        /// 【Q-31】引き上げボタン / R キーの長押し（実時間で1秒）。完了したら引き上げの入力を送る（次の Tick で競走中止）。
        /// </summary>
        private void UpdatePullOut()
        {
            var me = _simulator.Racers[_playerIndex];
            bool available = !_pullSent && !me.IsOut && !_simulator.IsFinished && _simulator.Tick > 0 && !_waitingRiskConfirm && !_waitingTutorial;
            bool held = _hud.IsPullOutHeld || (_input != null && _input.IsPullOutHeld);
            _pullHold = available && held ? _pullHold + Time.unscaledDeltaTime : 0f;
            if (available && _pullHold >= PullOutHoldSeconds)
            {
                _simulator.SubmitInput(_playerIndex, RaceInputType.PullOut);
                _pullSent = true;
                _pullHold = 0f;
            }

            // 傷んでいる以下になったら少し目立たせる（押せと促しはしない: 03 §7）
            _hud.UpdatePullOut(available, Mathf.Clamp01(_pullHold / PullOutHoldSeconds), me.DamageStage >= DamageStage.Damaged);
        }

        /// <summary>デバッグ・テスト用: 引き上げを長押しせずに送る。</summary>
        public void PullOutNow()
        {
            if (_simulator == null || _pullSent) return;
            _simulator.SubmitInput(_playerIndex, RaceInputType.PullOut);
            _pullSent = true;
        }

        private void UpdateHud()
        {
            UpdatePullOut();
            var player = _simulator.Racers[_playerIndex];
            double cooldownIfReleased = player.IsFurnaceActive ? _simulator.FurnaceRules.Cooldown(player.Entrant, player.FurnaceActiveSeconds) : -1;
            _furnaceHud.Refresh(player, _simulator.CanActivateFurnace(_playerIndex), _simulator.IsPerfectIgnitionTick(_simulator.Tick + 1), cooldownIfReleased);
            _cameraController.Boost = player.IsFurnaceActive && !player.IsFinished ? (player.FurnacePhase == FurnacePhase.ActiveRisk ? 1.2f : 1f) : 0f;
            _expressions?.Tick(Time.deltaTime * Mathf.Max(1f, _playbackSpeed));
            for (int i = 0; i < _views.Count; i++)
            {
                _views[i].SetFurnacePhase(_simulator.Racers[i].FurnacePhase);
                _views[i].SetSlipstream(_simulator.Racers[i].InWake && !_simulator.Racers[i].IsFinished);
                _views[i].SetOut(_simulator.Racers[i].IsRetired);
                if (_expressions != null) _views[i].SetExpression(_expressions.Evaluate(_simulator.Racers[i], _simulator.ElapsedSeconds));
            }

            double distance = _simulator.Course.Distance;
            float remaining = (float)((1.0 - player.Progress) * distance);
            _hud.UpdateStatus(player.Rank, _simulator.Racers.Count, SectionLabel(player.Segment), remaining,
                (float)player.CurrentSpeed, (float)(player.IsFinished ? player.FinishTimeSeconds : _simulator.ElapsedSeconds));

            _rows.Clear();
            var leader = _simulator.RacerAtRank(1);
            for (int rank = 1; rank <= _simulator.Racers.Count; rank++)
            {
                var r = _simulator.RacerAtRank(rank);
                string status;
                if (r.IsLost) status = "LOST";
                else if (r.IsPulledOut) status = "競走中止";
                else if (r.IsRetired) status = "リタイア";
                else if (r.IsFinished) status = FormatTime(r.FinishTimeSeconds);
                else if (rank == 1) status = SectionLabel(r.Segment);
                else status = $"+{(leader.Progress - r.Progress) * distance:0}m";
                _rows.Add(new RankingRow
                {
                    Name = r.Entrant.Name, Status = status, Color = RacerColor(r.Index), IsPlayer = r.Entrant.IsPlayer,
                    Icon = LookOf(r.Index)?.Icon, IsOut = r.IsRetired || r.IsLost || r.IsPulledOut,
                });
            }

            _hud.UpdateRanking(_rows);
            var playerLook = LookOf(_playerIndex);
            _hud.UpdateWound(player.DamageStage,
                playerLook?.Face, playerLook != null ? playerLook.Skin : Color.white);
            _hud.Minimap?.UpdateDots(_interpolated, _simulator.Racers);
        }

        /// <summary>実況（文字）を進めて、新しい行を HUD に出す。</summary>
        private void ProcessCommentary()
        {
            _commentator.Update();
            var lines = _commentator.Lines;
            // 早送り中に何行もたまったら、最後の行だけ出す（読めない速さで流さない）
            if (lines.Count - _shownCommentary > 1) _shownCommentary = lines.Count - 1;
            for (; _shownCommentary < lines.Count; _shownCommentary++) ShowCommentary(lines[_shownCommentary]);
        }

        private void ProcessEvents()
        {
            ProcessCommentary();
            var events = _simulator.Events;
            for (; _processedEvents < events.Count; _processedEvents++)
            {
                var e = events[_processedEvents];
                _expressions?.OnEvent(e);
                bool isPlayer = e.EntrantIndex == _playerIndex;
                Vector3 position = e.EntrantIndex >= 0 ? _currentPositions[e.EntrantIndex] : Vector3.zero;
                switch (e.Type)
                {
                    case RaceEventType.GoodFlow:
                        if (isPlayer) _hud.ShowNotice("流れに乗った！", new Color(0.6f, 1f, 0.7f), minor: true);
                        break;
                    // 【Q-17】川の横断面の出来事
                    case RaceEventType.FlowCoreEntered:
                        if (isPlayer) _hud.ShowNotice("流心に乗った！", new Color(0.65f, 0.95f, 1f), minor: true);
                        break;
                    case RaceEventType.RockHit:
                        _vfx.Splash(position, 22);
                        _views[e.EntrantIndex].Spin(1f, 0.85f, SpinDirection(e));
                        _views[e.EntrantIndex].Wobble(0.6f);
                        if (isPlayer)
                        {
                            _hud.ShowNotice("岩にぶつかった！", new Color(1f, 0.7f, 0.45f));
                            _cameraController.Punch(0.35f);
                        }

                        break;
                    case RaceEventType.BoostPad:
                        _vfx.Splash(position, 10);
                        _views[e.EntrantIndex].BoostFlash();
                        if (isPlayer)
                        {
                            _hud.ShowNotice("ダッシュ！ 加速の帯！", new Color(1f, 0.62f, 0.15f));
                            _hud.FlashSpeedLines(1.3f, new Color(1f, 0.92f, 0.7f));
                            _cameraController.Punch(0.35f);
                            _audio.PlayBoost();
                        }

                        break;
                    case RaceEventType.HazardHit when (HazardKind)(int)e.Value == HazardKind.Blossom:
                        // 【2026-11-27】花いかだ: 加速の帯と同じく、火の粉・光の尾・集中線
                        _vfx.Splash(position, 8);
                        _views[e.EntrantIndex].BoostFlash();
                        if (isPlayer)
                        {
                            _hud.ShowNotice("花いかだ！ ふわっと加速！", new Color(1f, 0.72f, 0.85f));
                            _hud.FlashSpeedLines(0.9f, new Color(1f, 0.85f, 0.92f));
                            _audio.PlayBoost();
                        }

                        break;
                    case RaceEventType.HazardHit when (HazardKind)(int)e.Value == HazardKind.Mud:
                        // 【2026-11-27】泥のにごり: 小さくぐらつく
                        _vfx.Splash(position, 6);
                        _views[e.EntrantIndex].Wobble(0.3f);
                        if (isPlayer)
                        {
                            _hud.ShowNotice("泥のにごり… 足が重い", new Color(0.85f, 0.7f, 0.5f), minor: true);
                            _audio.PlayBonk();
                        }

                        break;
                    case RaceEventType.Slipstream:
                        // 【2026-11-27】スリップストリーム: すぐ前の相手の後ろについた
                        if (isPlayer)
                        {
                            _hud.ShowNotice("スリップストリーム！", new Color(0.65f, 0.92f, 1f), minor: true);
                            _hud.FlashSpeedLines(0.7f, new Color(0.8f, 0.95f, 1f));
                        }

                        break;
                    case RaceEventType.HazardHit:
                    {
                        bool weed = (HazardKind)(int)e.Value == HazardKind.Weed;
                        _vfx.Splash(position, weed ? 8 : 20);
                        if (!weed)
                        {
                            _views[e.EntrantIndex].Spin(1f, 0.8f, SpinDirection(e));
                            _views[e.EntrantIndex].Wobble(0.6f);
                        }
                        else
                        {
                            _views[e.EntrantIndex].Wobble(0.4f);
                        }

                        if (isPlayer)
                        {
                            _hud.ShowNotice(weed ? "水草に絡まった…" : "流木にぶつかった！", weed ? new Color(0.6f, 0.9f, 0.5f) : new Color(1f, 0.7f, 0.45f));
                            if (!weed) _cameraController.Punch(0.3f);
                            _audio.PlayBonk();
                        }

                        break;
                    }
                    case RaceEventType.ItemHit:
                        _vfx.Splash(position, 16);
                        _views[e.EntrantIndex].Spin(1f, 0.9f, SpinDirection(e));
                        _views[e.EntrantIndex].Wobble(0.7f);
                        if (isPlayer)
                        {
                            string owner = e.OtherIndex >= 0 ? _simulator.Racers[e.OtherIndex].Entrant.Name : "悪葉っぱ";
                            _hud.ShowNotice($"{owner}のいがを踏んだ！", new Color(0.85f, 0.6f, 1f));
                            _cameraController.Punch(0.3f);
                            _audio.PlayBonk();
                        }

                        break;
                    case RaceEventType.RockSnag:
                        _vfx.Splash(position, 30);
                        _views[e.EntrantIndex].Wobble(1f);
                        if (isPlayer) _hud.ShowNotice("岩に引っかかった！", new Color(1f, 0.5f, 0.35f));
                        break;
                    case RaceEventType.EddyTrapped:
                        if (isPlayer) _hud.ShowNotice("よどみにつかまった…", new Color(0.75f, 0.85f, 0.95f));
                        break;
                    case RaceEventType.WhirlpoolCaught:
                        _vfx.Splash(position, 12);
                        _views[e.EntrantIndex].Spin(2f, 1.8f, SpinDirection(e));
                        if (isPlayer) _hud.ShowNotice("渦に巻かれた！", new Color(0.8f, 0.7f, 1f));
                        break;
                    case RaceEventType.PerfectIgnition:
                        if (isPlayer) _cameraController.Punch(0.4f);
                        break;
                    case RaceEventType.Stumble:
                        _vfx.Splash(position, 18);
                        _views[e.EntrantIndex].Spin(1f, 1.1f, SpinDirection(e));
                        _views[e.EntrantIndex].Wobble(0.8f);
                        if (isPlayer) _hud.ShowNotice("姿勢を崩した…", new Color(1f, 0.75f, 0.5f));
                        break;
                    case RaceEventType.Contact:
                        _vfx.Splash(position, 14);
                        // ぶつかった2体は逆向きに回る
                        _views[e.EntrantIndex].Spin(1f, 0.8f, SpinDirection(e));
                        _views[e.EntrantIndex].Wobble(0.5f);
                        if (e.OtherIndex >= 0 && e.OtherIndex < _views.Count)
                        {
                            _views[e.OtherIndex].Spin(1f, 0.8f, -SpinDirection(e));
                            _views[e.OtherIndex].Wobble(0.5f);
                        }

                        if (isPlayer || e.OtherIndex == _playerIndex) _hud.ShowNotice("接触！", new Color(1f, 0.55f, 0.45f));
                        break;
                    case RaceEventType.EnterSegment:
                        var segment = _simulator.Course.GetSegment(e.SegmentId);
                        if (segment.HasTag(SegmentTags.Waterfall) || segment.HasTag(SegmentTags.Rapid)) _vfx.Splash(position, 8);
                        if (isPlayer && e.Tick > 0 && IsShowPiece(segment)) _hud.ShowNotice($"{SectionLabel(segment)}！", Color.white, minor: true);
                        if (isPlayer && e.Tick > 0) ShowZoneHint(segment);
                        break;
                    case RaceEventType.BranchChoice:
                        if (isPlayer) _hud.ShowNotice($"→ {SectionLabel(_simulator.Course.GetSegment(e.SegmentId))}へ", new Color(0.8f, 0.9f, 1f), minor: true);
                        break;
                    case RaceEventType.FurnaceStart:
                        if (isPlayer)
                        {
                            _hud.ShowNotice("葉脈炉 始動！", new Color(1f, 0.9f, 0.4f));
                            _cameraController.Punch(0.6f);
                        }

                        break;
                    // 【Q-31】引き上げ: 語り手（の生き物）がすくい上げる演出と、ねぎらいのひとこと
                    case RaceEventType.PulledOut:
                        _views[e.EntrantIndex].LiftOut();
                        if (isPlayer)
                        {
                            _hud.ShowNotice("引き上げた", new Color(0.75f, 0.92f, 1f));
                            _hud.ShowHint("よく止めたね", 3.5f);
                            // 残りのレースは早送りで見届ける
                            _speedBeforePull = _playbackSpeed;
                            _playbackSpeed = Mathf.Max(_playbackSpeed, 4f);
                            _cameraController.Mode = RaceCameraMode.WidePack;
                        }

                        break;
                    // 【Q-10】傷みの段階が下がった瞬間は必ず演出する（「傷んでいる」「ぼろぼろ」は強め）
                    case RaceEventType.DamageStageDown:
                        if (isPlayer)
                        {
                            var stage = (DamageStage)(int)e.Value;
                            bool strong = stage >= DamageStage.Damaged;
                            _hud.ShowNotice($"傷みが進んだ…「{DamageStages.Label(stage)}」", strong ? new Color(1f, 0.55f, 0.3f) : new Color(1f, 0.85f, 0.6f));
                            if (strong) _cameraController.Punch(0.35f);
                        }

                        break;
                    case RaceEventType.FurnaceOverflow:
                        if (isPlayer)
                        {
                            _hud.ShowNotice("OVER FLOW!!", new Color(1f, 0.25f, 0.2f));
                            // 【Q-7】いのちを削っていることをその場で伝える（縮む日数は出さない）
                            _hud.ShowHint("「削れてるぞ…！」 長いほど晩年が短くなる");
                        }

                        break;
                    case RaceEventType.FurnaceRelease:
                        if (isPlayer) _hud.ShowNotice($"解除（{e.Value:0.0}秒）", new Color(0.9f, 0.95f, 1f), minor: true);
                        break;
                    case RaceEventType.FurnaceFailureOccurred:
                        _vfx.Splash(position, 30);
                        _views[e.EntrantIndex].Wobble(1f);
                        if (isPlayer) _hud.ShowNotice(FailureLabel((FurnaceFailure)(int)e.Value), new Color(1f, 0.35f, 0.3f));
                        break;
                    case RaceEventType.HotStart:
                        if (isPlayer) _hud.ShowNotice("熱いままスタート！", new Color(1f, 0.55f, 0.3f));
                        break;
                    case RaceEventType.SkillUsed:
                        var skill = (ObstructionSkill)(int)e.Value;
                        if (e.OtherIndex >= 0) _vfx.Splash(_currentPositions[e.OtherIndex], skill == ObstructionSkill.Ram ? 20 : 10);
                        if (e.OtherIndex >= 0 && skill == ObstructionSkill.Ram) _views[e.OtherIndex].Spin(1f, 0.8f, SpinDirection(e));
                        if (e.OtherIndex == _playerIndex) _hud.ShowNotice($"{_simulator.Racers[e.EntrantIndex].Entrant.Name}の{SkillLabel(skill)}！", new Color(0.85f, 0.6f, 1f));
                        else if (isPlayer) _hud.ShowNotice($"{SkillLabel(skill)}！", new Color(0.85f, 0.6f, 1f));
                        break;
                    case RaceEventType.CourseAccident:
                        _vfx.Splash(position, 40);
                        _views[e.EntrantIndex].Spin(2f, 1.4f, SpinDirection(e));
                        _views[e.EntrantIndex].Wobble(1f);
                        if (isPlayer) _hud.ShowNotice("事故！", new Color(1f, 0.3f, 0.25f));
                        break;
                    case RaceEventType.Retire:
                        if (isPlayer && !_simulator.Racers[_playerIndex].IsLost) _hud.ShowNotice("リタイア…", new Color(0.8f, 0.8f, 0.85f));
                        break;
                    case RaceEventType.Finish:
                        if (isPlayer)
                        {
                            _hud.ShowNotice($"ゴール！ {_simulator.Racers[_playerIndex].Rank}着", new Color(1f, 0.9f, 0.3f));
                            _audio.PlayCheer(_simulator.Racers[_playerIndex].Rank <= 3 ? 1f : 0.6f);
                        }

                        break;
                }
            }
        }

        /// <summary>回る向き（出来事ごとに決まる。同じレースの再生なら同じ向き）。</summary>
        private static float SpinDirection(RaceEvent e) => ((e.Tick + e.EntrantIndex) & 1) == 0 ? 1f : -1f;

        private void ShowResult()
        {
            _resultShown = true;
            var result = _simulator.BuildResult();
            string subtitle = _gameRace != null ? $"{_gameRace.Tournament.Name}　{_simulator.Course.Name}" : $"{_simulator.Course.Name}  Seed {_seed}";
            var rows = new List<ResultRow>();
            string playerTime = string.Empty;
            int playerRank = 0;
            double winnerTime = result.Placings.Count > 0 && result.Placings[0].Finished ? result.Placings[0].FinishTimeSeconds : -1;
            foreach (var placing in result.Placings)
            {
                var entrant = _simulator.Racers[placing.EntrantIndex].Entrant;
                string gap = placing.Rank > 1 && placing.Finished && winnerTime >= 0 ? $"+{placing.FinishTimeSeconds - winnerTime:0.00}秒" : string.Empty;
                rows.Add(new ResultRow
                {
                    Rank = placing.Rank, Name = entrant.Name, Time = placing.FormatTime(), Icon = LookOf(placing.EntrantIndex)?.Icon,
                    Color = RacerColor(placing.EntrantIndex), IsPlayer = entrant.IsPlayer, Gap = gap,
                });
                if (entrant.IsPlayer)
                {
                    playerTime = placing.FormatTime();
                    playerRank = placing.Rank;
                }
            }

            var buttons = new List<ResultButton>();
            if (_gameRace != null)
            {
                buttons.Add(new ResultButton { Label = "ホームへ", Color = new Color(1f, 0.6f, 0.15f), OnClick = CompleteGameRace });
            }
            else
            {
                buttons.Add(new ResultButton { Label = "もういちど", Color = new Color(0.2f, 0.6f, 0.95f), OnClick = StartRace });
                buttons.Add(new ResultButton { Label = "次のSeed", Color = new Color(0.2f, 0.6f, 0.95f), OnClick = () => { _seed++; StartRace(); } });
            }

            var me = _simulator.Racers[_playerIndex];
            _cameraController.Mode = RaceCameraMode.Result;
            // リザルトはキャラの顔が主役: 足元の輪を消し、日をカメラ側（キャラの正面やや上）から当てる
            if (_playerIndex < _views.Count)
            {
                _views[_playerIndex].SetMarkerVisible(false);
                var flat = new Vector3(_currentForwards[_playerIndex].x, 0f, _currentForwards[_playerIndex].z).normalized;
                var side = -Vector3.Cross(Vector3.up, flat);
                SceneAtmosphere.LightFrom(flat + side * 0.5f + Vector3.up * 1.1f);
            }
            // 【Q-31】引き上げたときは着順の代わりに「競走中止」。語り手は責めず、判断をねぎらう
            string placeOverride = me.IsPulledOut ? "競走中止" : null;
            int rank = playerRank > 0 ? playerRank : me.Rank;
            // 解説（ゲンさん）のひとこと。引き上げたときは責めず、判断をねぎらう
            string comment = me.IsPulledOut ? "よく止めたのう。この子はまた走れるぞ"
                : rank == 1 ? "見事な走りじゃった！ 育てた甲斐があったのう。"
                : rank <= 3 ? "よう粘った。表彰台じゃ、胸を張ってよいぞ。"
                : "今日は流れが向かんかった。次に向けて、また育ててやるんじゃな。";
            // レースのふりかえり（何が良くて何が悪かったか）
            var stats = new List<string>();
            if (!me.IsPulledOut && winnerTime >= 0 && rank > 1 && me.IsFinished) stats.Add($"1着と {me.FinishTimeSeconds - winnerTime:0.00}秒差");
            stats.Add($"加速の帯 {me.BoostPadHits}回");
            int bumps = me.RockHits + me.HazardHits + me.ItemHits;
            stats.Add(bumps == 0 ? "ノーミス！" : $"ぶつかった {bumps}回");
            if (me.FurnaceSecondsTotal > 0) stats.Add($"葉脈炉 {me.FurnaceSecondsTotal:0.0}秒");
            _hud.ShowRaceResult(subtitle, rank, me.Entrant.Name, me.IsPulledOut ? string.Empty : playerTime, rows, buttons, placeOverride, comment, stats);
        }

        /// <summary>レース結果を個体へ反映して保存し、Main シーンへ戻る。</summary>
        public void CompleteGameRace()
        {
            if (_gameRace == null || _gameCompleted || _simulator == null || !_simulator.IsFinished) return;
            _gameCompleted = true;
            var services = GameServices.Instance;
            var result = _simulator.BuildResult();
            services.LastOutcome = services.RaceDay.Complete(services.Session, _gameRace, result);
            LogRaceEnd(services, result);
            services.LastResult = result;
            services.PendingRace = null;
            services.SaveNow();
            SceneFader.LoadScene("Main");
        }

        private void OnGUI()
        {
            if (!_showDebugPanel || _simulator == null) return;

            // 開発用の操作パネル（正式な操作 UI は M8）。左側のランキングの下に縦に並べる
            const float x = 8f;
            const float w = 200f;
            const float h = 30f;
            float y = Screen.height * 0.52f;
            GUI.Label(new Rect(x, y, 600f, 22f), $"Seed {_seed} / {_simulator.Course.Id} / x{_playbackSpeed}  [Space]炉 [F]チャンス");
            y += 24f;
            if (GUI.Button(new Rect(x, y, w / 2 - 2, h), "同Seed再実行")) StartRace();
            if (GUI.Button(new Rect(x + w / 2, y, w / 2, h), "次のSeed")) { _seed++; StartRace(); }
            y += h + 4f;
            if (GUI.Button(new Rect(x, y, w / 2 - 2, h), "コース切替"))
            {
                _courseIndex = (_courseIndex + 1) % _courseIds.Count;
                StartRace();
            }

            if (GUI.Button(new Rect(x + w / 2, y, w / 2, h), $"カメラ:{CameraLabel()}"))
            {
                _cameraController.Mode = _cameraController.Mode == RaceCameraMode.PlayerFollow ? RaceCameraMode.WidePack : RaceCameraMode.PlayerFollow;
            }

            y += h + 4f;
            float[] speeds = { 1f, 2f, 4f, 8f };
            for (int i = 0; i < speeds.Length; i++)
            {
                if (GUI.Button(new Rect(x + i * (w / 4), y, w / 4 - 2, h), $"x{speeds[i]}")) _playbackSpeed = speeds[i];
            }

            y += h + 4f;
            // おまかせ炉・AI作戦は次のレースから反映（レース中の切替はしない）
            if (GUI.Button(new Rect(x, y, w / 2 - 2, h), $"おまかせ:{(_autoFurnace ? "ON" : "OFF")}")) _autoFurnace = !_autoFurnace;
            if (GUI.Button(new Rect(x + w / 2, y, w / 2, h), $"作戦:{AiStyleLabel(_playerAiStyle)}"))
            {
                _playerAiStyle = (AiStyle)(((int)_playerAiStyle + 1) % 3);
            }

            y += h + 4f;
            if (GUI.Button(new Rect(x, y, w, h), $"進路:{(_manualSteer ? "自分で" : "おまかせ")}")) _manualSteer = !_manualSteer;

            y += h + 4f;
            if (GUI.Button(new Rect(x, y, w / 2 - 2, h), $"耐久:{_playerDurability}"))
            {
                _playerDurability = _playerDurability > 45 ? 45 : (_playerDurability > 15 ? 15 : 100);
            }

            if (GUI.Button(new Rect(x + w / 2, y, w / 2, h), $"疲労:{_playerFatigue}")) _playerFatigue = _playerFatigue > 0 ? 0 : 80;
        }

        private string CameraLabel()
        {
            switch (_cameraController.Mode)
            {
                case RaceCameraMode.WidePack: return "全体";
                case RaceCameraMode.Finish: return "ゴール";
                default: return "追従";
            }
        }

        private void ShowLost(RacerState me)
        {
            var lines = new List<string>
            {
                $"<size=56>{me.Entrant.Name}は、</size>",
                "<size=56>流れの向こうへ旅立った。</size>",
                "",
                $"{_simulator.Course.Name}　{me.Progress:P0} 地点",
                $"最後の葉脈炉　{me.MaxFurnaceSeconds:0.0} 秒",
                "",
                "<size=26>思い出アルバムへ（クリック / Space）</size>",
            };
            _hud.ShowLost(string.Join("\n", lines));
        }

        private static Color RiskColor(RiskLevel level)
        {
            switch (level)
            {
                case RiskLevel.Safe: return new Color(0.45f, 0.95f, 0.55f);
                case RiskLevel.Caution: return new Color(1f, 0.85f, 0.3f);
                case RiskLevel.Danger: return new Color(1f, 0.45f, 0.25f);
                default: return new Color(1f, 0.15f, 0.2f);
            }
        }

        /// <summary>渦（妨害）の区間を水面の紫の円で見せる。</summary>
        private void SyncWhirlViews()
        {
            var zones = _simulator.WhirlZones;
            var expired = new List<WhirlZone>();
            foreach (var pair in _whirlViews)
            {
                bool alive = false;
                foreach (var z in zones)
                {
                    if (z == pair.Key) alive = true;
                }

                if (!alive) expired.Add(pair.Key);
            }

            foreach (var zone in expired)
            {
                Destroy(_whirlViews[zone]);
                _whirlViews.Remove(zone);
            }

            foreach (var zone in zones)
            {
                if (_whirlViews.ContainsKey(zone)) continue;
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(disc.GetComponent<Collider>());
                disc.name = "Whirl";
                double middle = (zone.From + zone.To) / 2.0;
                disc.transform.position = _geometry.Point(zone.Segment, middle, 0f) + Vector3.up * 0.06f;
                float width = _geometry.WidthAt(zone.Segment, middle);
                disc.transform.localScale = new Vector3(width * 0.9f, 0.02f, (float)(zone.To - zone.From));
                disc.transform.rotation = Quaternion.LookRotation(_geometry.Tangent(zone.Segment.ProgressAt(middle)));
                var renderer = disc.GetComponent<Renderer>();
                renderer.sharedMaterial = _markerMaterial;
                var block = new MaterialPropertyBlock();
                block.SetColor(BaseColorId, new Color(0.55f, 0.35f, 0.85f));
                renderer.SetPropertyBlock(block);
                _whirlViews[zone] = disc;
            }
        }

        /// <summary>悪葉っぱの落としたいが（いが落とし）を水面に浮かべる。当たったか時間切れで消えたものは片づける。</summary>
        private void SyncDroppedItems()
        {
            var items = _simulator.DroppedItems;
            List<int> expired = null;
            foreach (var pair in _itemViews)
            {
                bool alive = false;
                foreach (var item in items)
                {
                    if (item.Id == pair.Key) alive = true;
                }

                if (!alive) (expired ?? (expired = new List<int>())).Add(pair.Key);
            }

            if (expired != null)
            {
                foreach (int id in expired)
                {
                    Destroy(_itemViews[id]);
                    _itemViews.Remove(id);
                }
            }

            foreach (var item in items)
            {
                if (_itemViews.ContainsKey(item.Id)) continue;
                float width = (float)_balance.Lane.RacerWidthMeters;
                float halfFree = Mathf.Max(0f, (_geometry.WidthAt(item.Segment, item.Offset) - width) / 2f);
                var position = _geometry.Point(item.Segment, item.Offset, (float)item.Lateral * halfFree);
                _itemViews[item.Id] = RiverEnvironmentBuilder.Burr(position, _bankMaterial, item.Id);
                _vfx.Splash(position, 6);
            }

            // ぷかぷか浮かせて回す
            foreach (var pair in _itemViews)
            {
                var t = pair.Value.transform;
                t.Rotate(Vector3.up, 60f * Time.deltaTime, Space.World);
            }
        }

        /// <summary>11 §8: レース結果・炉の始動タイミング・OVER FLOW・ロスト。</summary>
        private void LogRaceEnd(GameServices services, RaceResult result)
        {
            var placing = result.PlacingOf(_playerIndex);
            var starts = new List<double>();
            int overflows = 0;
            int failures = 0;
            foreach (var e in result.Events)
            {
                if (e.EntrantIndex != _playerIndex) continue;
                if (e.Type == RaceEventType.FurnaceStart) starts.Add(System.Math.Round(e.Tick / (double)_simulator.TickRate, 1));
                else if (e.Type == RaceEventType.FurnaceOverflow) overflows++;
                else if (e.Type == RaceEventType.FurnaceFailureOccurred) failures++;
            }

            services.Log("race_end", ("tournament", _gameRace.Tournament.Id), ("rank", placing.Rank), ("timeMs", placing.FinishTimeMilliseconds),
                ("retired", placing.Retired), ("lost", placing.Lost), ("furnaceStartSeconds", starts), ("overflows", overflows), ("failures", failures),
                ("maxFurnaceSeconds", System.Math.Round(placing.MaxFurnaceSeconds, 2)), ("autoFurnace", _simulator.Racers[_playerIndex].AutoControl));
            if (placing.Lost) services.Log("lost", ("character", _gameRace.CharacterId), ("tournament", _gameRace.Tournament.Id));
        }

        private static string SkillLabel(ObstructionSkill skill) => RaceCommentator.SkillName(skill);

        private static string AiStyleLabel(AiStyle style)
        {
            switch (style)
            {
                case AiStyle.Safe: return "安全";
                case AiStyle.Aggressive: return "攻める";
                default: return "標準";
            }
        }

        private static string FailureLabel(FurnaceFailure failure)
        {
            switch (failure)
            {
                case FurnaceFailure.MinorDamage: return "炉が止まった…";
                case FurnaceFailure.FurnaceDamage: return "炉が壊れた！";
                case FurnaceFailure.Blow: return "ブロー！！";
                default: return "重大故障！！";
            }
        }

        private static bool IsShowPiece(FlowSegment segment)
        {
            return segment.HasTag(SegmentTags.Rapid) || segment.HasTag(SegmentTags.Waterfall)
                || segment.HasTag(SegmentTags.Whirlpool) || segment.HasTag(SegmentTags.Narrow);
        }

        /// <summary>Segment の表示名（タグから決める）。</summary>
        public static string SectionLabel(FlowSegment segment) => RaceCommentator.SectionName(segment);

        private static string FormatTime(double seconds)
        {
            long ms = (long)System.Math.Round(seconds * 1000.0);
            return $"{ms / 60000:00}:{ms / 1000 % 60:00}.{ms % 1000:000}";
        }
    }
}
