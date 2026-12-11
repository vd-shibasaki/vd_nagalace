using System.Collections.Generic;
using NagaRace.Presentation.App;
using NagaRace.Presentation.Environment;
using NagaRace.Presentation.Race;
using NagaRace.Presentation.Characters;
using UnityEngine;

namespace NagaRace.Presentation.Main
{
    /// <summary>
    /// Main シーンの起動（SC-01 Boot）。サービスを用意し、画面を組み立てて最初の画面を出す。
    /// </summary>
    public sealed class AppBootstrap : MonoBehaviour
    {
        [SerializeField] private GameDataAssets _assets = new GameDataAssets();
        [SerializeField] private Font _font;
        /// <summary>太字（ボタン・見出し）。細いフォントを機械的に太らせると小さな文字がにじむため、別に持つ。</summary>
        [SerializeField] private Font _boldFont;
        [SerializeField] private Material _groundMaterial;
        [SerializeField] private Material _waterMaterial;
        [SerializeField] private Material _racerMaterial;
        [SerializeField] private Material _markerMaterial;
        /// <summary>空（スカイボックス）。06 §12。</summary>
        [SerializeField] private Material _skyMaterial;
        /// <summary>葉っぱの冠・舟（頂点カラー）。</summary>
        [SerializeField] private Material _leafMaterial;
        /// <summary>顔（表情テクスチャ）。</summary>
        [SerializeField] private Material _faceMaterial;
        /// <summary>種族ごとの見た目（顔・アイコン・色）。</summary>
        [SerializeField] private NagaRace.Presentation.Characters.CharacterVisualCatalog _characters;
        /// <summary>葉脈炉の光の輪・引き波（加算合成）。育成の「葉脈炉同調」で使う。</summary>
        [SerializeField] private Material _glowMaterial;
        /// <summary>UI 素材（パネル・ボタン・アイコン・ロゴ）。なければコードで描いた仮素材。</summary>
        [SerializeField] private UiArtCatalog _uiArt;
        /// <summary>背景モジュール（岩・木・鳥居・橋など）のモデル。なければコードで作った仮の形。</summary>
        [SerializeField] private NagaRace.Presentation.Environment.EnvironmentArtCatalog _environmentArt;

        public MainUi Ui { get; private set; }
        public HomeStage Stage { get; private set; }

        private void Awake()
        {
            UiKit.Font = _font;
            UiKit.BoldFont = _boldFont;
            UiKit.Characters = _characters;
            if (_uiArt != null) UiSprites.Art = _uiArt;
            NagaRace.Presentation.Environment.EnvironmentArt.Catalog = _environmentArt;
            var services = GameServices.Ensure(_assets);
            SessionTracker.Ensure();

            Ui = gameObject.AddComponent<MainUi>();
            Ui.Initialize(
                new TitleScreen(Ui),
                new HomeScreen(Ui),
                new CharactersScreen(Ui),
                new CharacterDetailScreen(Ui),
                new TrainingScreen(Ui),
                new WeekPlanScreen(Ui),
                new CalendarScreen(Ui),
                new EntryScreen(Ui),
                new ResultScreen(Ui),
                new SettingsScreen(Ui),
                new ParentTreeScreen(Ui));

            Stage = new GameObject("HomeStage").AddComponent<HomeStage>();
            Stage.Build(_groundMaterial, _waterMaterial, new NagaRace.Presentation.Characters.CharacterMaterials(_racerMaterial, _leafMaterial, _faceMaterial, _characters), _markerMaterial, _skyMaterial, _characters, _glowMaterial);
            Stage.Bind(Ui);
            Ui.Stage = Stage;

            if (services.LastOutcome != null && services.Session != null)
            {
                // Race シーンから戻ってきた
                Ui.ShowRoot<ResultScreen>();
                services.LastOutcome = null;
            }
            else if (services.Session != null)
            {
                Ui.ShowRoot<HomeScreen>();
            }
            else
            {
                Ui.ShowRoot<TitleScreen>();
            }
        }
    }

    /// <summary>
    /// ホームの3D背景（03 §2: メニュー表ではなく「川辺の小さな拠点」）。手持ちの葉っぱが池に浮かんでのんびりしている。
    /// </summary>
    public sealed class HomeStage : MonoBehaviour
    {
        private readonly List<RacerView> _leaves = new List<RacerView>();
        private readonly List<(float angle, float speed, float radius)> _paths = new List<(float, float, float)>();
        private readonly List<float> _moodTimers = new List<float>();
        private NagaRace.Presentation.Characters.CharacterMaterials _materials;
        private NagaRace.Presentation.Characters.CharacterVisualCatalog _characters;
        private Material _marker;
        private Material _glow;
        private string _signature;
        private MainUi _ui;

        // 育成画面: 育成中のキャラを池のほとりで見せる（03 §4）
        // 少し低く、水平寄りに見て、奥の民家の屋根・滝の上・空と雪山まで画面に入れる（art_reference「1 ホーム（拠点）画面」）
        private static readonly Vector3 HomeCameraPosition = new Vector3(4, 3.6f, -10.5f);
        private static readonly Vector3 HomeCameraLookAt = new Vector3(4, 1.6f, 6f);
        private const float HomeFov = 50f;
        private const float TrainingFov = 36f;
        private static readonly Vector3 TrainingSpot = new Vector3(4f, 0.1f, 1.6f);
        private TrainingPerformer _trainee;
        private RectTransform _trainingWindow;

        // ホーム: 選んでいる葉っぱを池の手前に大きく映す（画面の主役。UI は四隅に寄せる）
        private static readonly Vector3 HomeSpot = new Vector3(3.2f, 0.1f, 0.6f);
        private static readonly Vector3 HomeSpotDirection = new Vector3(0.12f, 0.17f, -1f);
        /// <summary>ホームで主役が映る画面上の位置（ビューポート）と、画面の高さに占める割合。</summary>
        private static readonly Vector2 HomeSpotViewport = new Vector2(0.4f, 0.44f);
        private const float HomeSpotFill = 0.5f;
        private const float HomeSpotFov = 40f;
        private const float SpotScale = 1.7f;
        /// <summary>葉っぱ（舟込み）の高さの目安（大きさ 1 のとき）。</summary>
        private const float LeafHeight = 2.6f;
        /// <summary>手持ちの葉っぱの id（_leaves と同じ並び）。</summary>
        private readonly List<string> _ids = new List<string>();
        private int _spotIndex = -1;
        /// <summary>0 = ホームの眺め、1 = 育成のキャラに寄った眺め。</summary>
        private float _focus;

        /// <summary>育成中のキャラ（育成画面の間だけ。テスト用にも公開）。</summary>
        public TrainingPerformer Trainee => _trainee;

        public void Bind(MainUi ui)
        {
            _ui = ui;
        }

        public void Build(Material ground, Material water, NagaRace.Presentation.Characters.CharacterMaterials materials, Material marker, Material sky,
            NagaRace.Presentation.Characters.CharacterVisualCatalog characters, Material glow = null)
        {
            _materials = materials;
            _characters = characters;
            _marker = marker;
            _glow = glow;
            // 川辺の小さな拠点: 池・砂利の岸・草地・木々・葦・花（06 §12。レースの川と同じ部品で作る）
            HomeScenery.Build(transform, new Vector3(4, 0, 4), ground, water);

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = HomeCameraPosition;
                camera.transform.LookAt(HomeCameraLookAt);
                camera.fieldOfView = HomeFov;
            }

            SceneAtmosphere.Apply(camera, sky, fogStart: 45f, fogEnd: 260f);
        }

        private void Update()
        {
            var services = GameServices.Instance;
            UpdateTrainingFocus();
            if (services?.Session == null)
            {
                ShowTitleLeaves();
                return;
            }

            // 手持ちが変わったときだけ作り直す
            string signature = string.Join(",", System.Linq.Enumerable.Select(services.Session.Roster.Active, c => c.Id));
            if (signature == _signature)
            {
                UpdateSpotlight();
                Wander();
                return;
            }
            _signature = signature;
            foreach (var leaf in _leaves) Destroy(leaf.gameObject);
            _leaves.Clear();
            _paths.Clear();
            _moodTimers.Clear();
            _ids.Clear();
            _spotIndex = -1;

            var active = services.Session.Roster.Active;
            for (int i = 0; i < active.Count; i++)
            {
                float angle = i * Mathf.PI * 2f / Mathf.Max(1, active.Count);
                var look = _characters != null ? _characters.Find(active[i].SpeciesId, active[i].Id) : null;
                var view = RacerView.Create(active[i].Name, look, NagaRace.Presentation.App.UiKit.SpeciesColor(active[i].SpeciesId), false, _materials, _marker, i,
                    null, active[i].Appearance, active[i].MutationId);
                _moodTimers.Add(1f + i * 0.8f);
                view.transform.SetParent(transform, false);
                // ホームはキャラを眺める場所なので大きめに（顔と表情が見えるように）
                view.transform.localScale = Vector3.one * 1.45f;
                view.SetPose(new Vector3(4 + Mathf.Cos(angle) * 4f, 0.1f, 4 + Mathf.Sin(angle) * 2.5f), new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle)));
                _leaves.Add(view);
                _ids.Add(active[i].Id);
                // 一枚ずつ違う速さ・半径で池をのんびり回る
                _paths.Add((angle, 0.12f + 0.05f * (i % 3), 0.7f + 0.15f * (i % 2)));
            }
        }

        /// <summary>タイトル画面（まだセーブがない）: 種族の違う葉っぱたちを池に浮かべて見せる。</summary>
        private void ShowTitleLeaves()
        {
            if (_signature == "title")
            {
                Wander();
                return;
            }

            _signature = "title";
            foreach (var leaf in _leaves) Destroy(leaf.gameObject);
            _leaves.Clear();
            _paths.Clear();
            _moodTimers.Clear();
            _ids.Clear();
            _spotIndex = -1;
            if (_characters == null) return;

            var species = new List<string>();
            foreach (var look in _characters.Looks)
            {
                if (look == null || species.Contains(look.SpeciesId) || look.SpeciesId == "bad_leaf") continue;
                species.Add(look.SpeciesId);
                if (species.Count >= 5) break;
            }

            for (int i = 0; i < species.Count; i++)
            {
                float angle = i * Mathf.PI * 2f / species.Count;
                var look = _characters.Find(species[i]);
                var view = RacerView.Create(look.DisplayName, look, NagaRace.Presentation.App.UiKit.SpeciesColor(species[i]), false, _materials, _marker, i);
                view.transform.SetParent(transform, false);
                view.transform.localScale = Vector3.one * 1.6f;
                // タイトルではみんなこちらを向いて並ぶ
                if (view.Rig != null) view.Rig.FaceCameraAmount = 1f;
                _leaves.Add(view);
                _moodTimers.Add(0.5f + i * 0.6f);
                _paths.Add((angle, 0.12f + 0.05f * (i % 3), 0.7f + 0.15f * (i % 2)));
            }

            Wander();
        }

        /// <summary>
        /// 育成画面で、育成中のキャラを池のほとりに出す。window は画面上でキャラを見せる枠（カメラはこの枠の中央にキャラを映す）。
        /// </summary>
        public TrainingPerformer ShowTraining(NagaRace.Domain.Characters.CharacterState character, RectTransform window)
        {
            _trainingWindow = window;
            if (_trainee != null && _trainee.CharacterId == character.Id) return _trainee;
            if (_trainee != null) Destroy(_trainee.gameObject);
            var look = _characters != null ? _characters.Find(character.SpeciesId, character.Id) : null;
            var view = RacerView.Create(character.Name, look, NagaRace.Presentation.App.UiKit.SpeciesColor(character.SpeciesId), false, _materials, _marker, 0,
                _glow, character.Appearance, character.MutationId);
            _trainee = TrainingPerformer.Create(transform, character.Id, view, TrainingSpot, _materials.Body, _marker);
            return _trainee;
        }

        /// <summary>育成画面（と、レースを終えた子の顔を見せるリザルト）で、枠の中にキャラを映しているか。</summary>
        private Vector2 _windowCenter;
        private float _windowHeight;
        private bool _windowReady;

        private bool IsTrainingShown => _trainee != null && _ui != null && (_ui.Current is TrainingScreen || _ui.Current is ResultScreen)
            && _trainingWindow != null && _trainingWindow.gameObject.activeInHierarchy;

        /// <summary>育成画面の間はキャラに寄り、離れたらホームの眺めへ戻す（池の葉っぱたちは育成中は隠す）。</summary>
        private void UpdateTrainingFocus()
        {
            bool training = IsTrainingShown;
            if (!training && _trainee != null && _focus <= 0.001f)
            {
                Destroy(_trainee.gameObject);
                _trainee = null;
            }

            foreach (var leaf in _leaves)
            {
                if (leaf.gameObject.activeSelf == training) leaf.gameObject.SetActive(!training);
            }

            if (_trainee != null && _trainee.gameObject.activeSelf != training) _trainee.gameObject.SetActive(training);
            _focus = Mathf.MoveTowards(_focus, training ? 1f : 0f, Time.deltaTime * 2.5f);
            ApplyCamera();
        }

        /// <summary>選んでいる葉っぱを主役の位置へ（ほかの葉っぱは奥で池を回る）。</summary>
        private void UpdateSpotlight()
        {
            string selected = _ui != null ? _ui.SelectedCharacter?.Id : null;
            int index = selected != null ? _ids.IndexOf(selected) : -1;
            if (index == _spotIndex) return;
            if (_spotIndex >= 0 && _spotIndex < _leaves.Count)
            {
                _leaves[_spotIndex].transform.localScale = Vector3.one * 1.45f;
                if (_leaves[_spotIndex].Rig != null) _leaves[_spotIndex].Rig.FaceCameraAmount = 0.72f;
            }

            _spotIndex = index;
            if (_spotIndex < 0) return;
            var spot = _leaves[_spotIndex];
            spot.transform.localScale = Vector3.one * SpotScale;
            if (spot.Rig != null) spot.Rig.FaceCameraAmount = 1f;
        }

        /// <summary>今の寄り具合でカメラを置く（描画先の大きさが変わったときにも呼ぶ。スクリーンショットなど）。</summary>
        public void ApplyCamera()
        {
            var camera = Camera.main;
            if (camera == null) return;

            // ホームの眺め: 主役がいれば主役を画面の中央やや左に大きく、いなければ池の全景
            Vector3 homePosition;
            Quaternion homeRotation;
            float homeFov;
            if (_spotIndex >= 0)
            {
                homeFov = HomeSpotFov;
                Frame(camera, HomeSpot + Vector3.up * (LeafHeight * SpotScale * 0.42f), HomeSpotViewport, HomeSpotFill, LeafHeight * SpotScale, homeFov,
                    HomeSpotDirection, out homePosition, out homeRotation);
            }
            else
            {
                homeFov = HomeFov;
                homePosition = HomeCameraPosition;
                homeRotation = Quaternion.LookRotation(HomeCameraLookAt - HomeCameraPosition, Vector3.up);
            }

            if (_focus <= 0.001f)
            {
                camera.transform.SetPositionAndRotation(homePosition, homeRotation);
                camera.fieldOfView = homeFov;
                _windowReady = false;
                return;
            }

            // 育成: 枠の中央（ビューポート座標）と高さの割合
            var center = new Vector2(0.3f, 0.6f);
            float height = 0.4f;
            var canvas = _trainingWindow != null ? _trainingWindow.GetComponentInParent<Canvas>() : null;
            if (canvas != null)
            {
                // キャンバス全体に対する枠の位置（描画モードや解像度によらない割合）
                var root = (RectTransform)canvas.rootCanvas.transform;
                var corners = new Vector3[4];
                _trainingWindow.GetWorldCorners(corners);
                Vector2 min = root.InverseTransformPoint(corners[0]);
                Vector2 max = root.InverseTransformPoint(corners[2]);
                var size = root.rect.size;
                if (size.x > 1f && size.y > 1f)
                {
                    min = (min - root.rect.min) / size;
                    max = (max - root.rect.min) / size;
                    center = (min + max) * 0.5f;
                    height = Mathf.Clamp(max.y - min.y, 0.15f, 1f);
                }
            }

            // 【2026-11-27】枠が切り替わったとき（育成の演出で画面いっぱいに寄る など）は、カメラをなめらかに寄せる
            if (!_windowReady)
            {
                _windowCenter = center;
                _windowHeight = height;
                _windowReady = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4.5f);
                _windowCenter = Vector2.Lerp(_windowCenter, center, k);
                _windowHeight = Mathf.Lerp(_windowHeight, height, k);
            }

            center = _windowCenter;
            height = _windowHeight;

            // キャラ（葉っぱ・舟込みで高さ約 2.6）が枠の高さの 6 割に収まる距離
            Frame(camera, TrainingSpot + Vector3.up * 1.15f, center, 0.6f * height, LeafHeight, TrainingFov, new Vector3(0f, 0.42f, -1f),
                out var trainingPosition, out var trainingRotation);
            float e = Ease(_focus);
            camera.transform.SetPositionAndRotation(Vector3.Lerp(homePosition, trainingPosition, e), Quaternion.Slerp(homeRotation, trainingRotation, e));
            camera.fieldOfView = Mathf.Lerp(homeFov, TrainingFov, e);
        }

        /// <summary>
        /// lookAt を画面上の center（ビューポート）に、高さ subjectHeight のものが画面の高さの fill の割合で映るカメラの位置と向き。
        /// direction は lookAt から見たカメラの方向。視野角が狭いので、向きを少し振って位置を合わせても歪みはほぼ出ない。
        /// </summary>
        private static void Frame(Camera camera, Vector3 lookAt, Vector2 center, float fill, float subjectHeight, float fov, Vector3 direction,
            out Vector3 position, out Quaternion rotation)
        {
            float tanV = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float distance = Mathf.Clamp(subjectHeight / (Mathf.Max(0.05f, fill) * 2f * tanV), 4f, 22f);
            position = lookAt + direction.normalized * distance;
            float tanH = tanV * camera.aspect;
            float yaw = -Mathf.Atan((center.x * 2f - 1f) * tanH) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan((center.y * 2f - 1f) * tanV) * Mathf.Rad2Deg;
            rotation = Quaternion.LookRotation(lookAt - position, Vector3.up) * Quaternion.Euler(pitch, yaw, 0f);
        }

        private static float Ease(float t) => t * t * (3f - 2f * t);

        /// <summary>葉っぱたちが池でのんびり過ごす（03 §2: 眠る・水に浮く・他キャラと話す などの代わり）。</summary>
        private void Wander()
        {
            bool title = _signature == "title";
            for (int i = 0; i < _leaves.Count; i++)
            {
                if (title)
                {
                    // タイトル: 池の手前に横一列で浮かび、ゆっくり揺れる
                    float x = 4f + (i - (_leaves.Count - 1) * 0.5f) * 2.3f;
                    float sway = Mathf.Sin(Time.time * 0.8f + i * 1.3f);
                    _leaves[i].SetPose(new Vector3(x, 0.1f, 0.9f + 0.25f * sway + (i % 2) * 0.5f), new Vector3(0.6f * sway, 0f, -1f));
                }
                else if (i == _spotIndex)
                {
                    // 主役: 手前で少しだけ揺れながら、斜めに浮かぶ（顔はカメラへ振り向く）
                    float sway = Mathf.Sin(Time.time * 0.6f);
                    _leaves[i].SetPose(HomeSpot + new Vector3(0.15f * sway, 0f, 0.1f * Mathf.Cos(Time.time * 0.5f)), new Vector3(-0.8f, 0f, -0.6f + 0.1f * sway));
                }
                else
                {
                    var (angle, speed, radius) = _paths[i];
                    angle += speed * Time.deltaTime * (i % 2 == 0 ? 1f : -1f);
                    _paths[i] = (angle, speed, radius);
                    // 主役がいるときは奥の方を回る（主役と重ならないように）
                    var center = _spotIndex >= 0 ? new Vector3(5.6f, 0f, 6f) : new Vector3(4f, 0f, 4f);
                    float rx = _spotIndex >= 0 ? 3.8f : 4.5f;
                    float rz = _spotIndex >= 0 ? 2.0f : 2.8f;
                    var position = new Vector3(center.x + Mathf.Cos(angle) * rx * radius, 0.1f, center.z + Mathf.Sin(angle) * rz * radius);
                    var forward = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle)) * (i % 2 == 0 ? 1f : -1f);
                    _leaves[i].SetPose(position, forward);
                }

                // 池を回っている葉っぱは、短い足でトコトコ漕ぐ（クリボー風の歩き）。主役とタイトルはその場で待機
                if (_leaves[i].Rig != null)
                {
                    bool moving = !title && i != _spotIndex;
                    _leaves[i].Rig.BaseMotion = moving ? CharacterMotion.Walk : CharacterMotion.Idle;
                }

                UpdateMood(i);
            }
        }

        /// <summary>池でのんびりしている顔（ふつう・わくわく・ねむい・うっとり・どや を気まぐれに）。</summary>
        private void UpdateMood(int index)
        {
            _moodTimers[index] -= Time.deltaTime;
            if (_moodTimers[index] > 0f) return;
            var moods = new[]
            {
                NagaRace.Presentation.Characters.FaceExpression.Normal,
                NagaRace.Presentation.Characters.FaceExpression.Normal,
                NagaRace.Presentation.Characters.FaceExpression.Excited,
                NagaRace.Presentation.Characters.FaceExpression.Sleepy,
                NagaRace.Presentation.Characters.FaceExpression.Love,
                NagaRace.Presentation.Characters.FaceExpression.Smug,
            };
            var mood = moods[Random.Range(0, moods.Length)];
            // 【2026-11-27】主役は、調子・疲れ・傷みに合わせた顔をよく見せる（名札の顔の絵の代わり。Q-22）
            var selected = index == _spotIndex && _ui != null ? _ui.SelectedCharacter : null;
            if (selected != null && Random.value < 0.6f) mood = HomeScreen.MoodFace(selected);
            _leaves[index].SetExpression(mood);
            _moodTimers[index] = Random.Range(3f, 7f);
        }
    }
}
