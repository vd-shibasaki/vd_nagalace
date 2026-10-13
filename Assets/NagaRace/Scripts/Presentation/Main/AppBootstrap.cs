using System.Collections.Generic;
using NagaRace.Presentation.App;
using NagaRace.Presentation.Environment;
using NagaRace.Presentation.Race;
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

        public MainUi Ui { get; private set; }
        public HomeStage Stage { get; private set; }

        private void Awake()
        {
            UiKit.Font = _font;
            UiKit.Characters = _characters;
            var services = GameServices.Ensure(_assets);
            SessionTracker.Ensure();

            Ui = gameObject.AddComponent<MainUi>();
            Ui.Initialize(
                new TitleScreen(Ui),
                new HomeScreen(Ui),
                new CharactersScreen(Ui),
                new CharacterDetailScreen(Ui),
                new TrainingScreen(Ui),
                new CalendarScreen(Ui),
                new EntryScreen(Ui),
                new ResultScreen(Ui),
                new SettingsScreen(Ui),
                new ParentTreeScreen(Ui));

            Stage = new GameObject("HomeStage").AddComponent<HomeStage>();
            Stage.Build(_groundMaterial, _waterMaterial, new NagaRace.Presentation.Characters.CharacterMaterials(_racerMaterial, _leafMaterial, _faceMaterial), _markerMaterial, _skyMaterial, _characters, _glowMaterial);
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
        private static readonly Vector3 HomeCameraPosition = new Vector3(4, 7.5f, -8.5f);
        private static readonly Vector3 HomeCameraLookAt = new Vector3(4, 0.4f, 3.5f);
        private const float HomeFov = 50f;
        private const float TrainingFov = 36f;
        private static readonly Vector3 TrainingSpot = new Vector3(4f, 0.1f, 1.6f);
        private TrainingPerformer _trainee;
        private RectTransform _trainingWindow;
        /// <summary>0 = ホームの眺め、1 = 育成のキャラに寄った眺め。</summary>
        private float _focus;
        private bool _focused;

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
            if (services?.Session == null) return;

            // 手持ちが変わったときだけ作り直す
            string signature = string.Join(",", System.Linq.Enumerable.Select(services.Session.Roster.Active, c => c.Id));
            if (signature == _signature)
            {
                Wander();
                return;
            }
            _signature = signature;
            foreach (var leaf in _leaves) Destroy(leaf.gameObject);
            _leaves.Clear();
            _paths.Clear();
            _moodTimers.Clear();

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
                // 一枚ずつ違う速さ・半径で池をのんびり回る
                _paths.Add((angle, 0.12f + 0.05f * (i % 3), 0.7f + 0.15f * (i % 2)));
            }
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

        private bool IsTrainingShown => _trainee != null && _ui != null && _ui.Current is TrainingScreen && _trainingWindow != null && _trainingWindow.gameObject.activeInHierarchy;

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

        /// <summary>今の寄り具合でカメラを置く（描画先の大きさが変わったときにも呼ぶ。スクリーンショットなど）。</summary>
        public void ApplyCamera()
        {
            var camera = Camera.main;
            if (camera == null) return;
            if (_focus <= 0.001f)
            {
                if (_focused)
                {
                    camera.transform.position = HomeCameraPosition;
                    camera.transform.LookAt(HomeCameraLookAt);
                    camera.fieldOfView = HomeFov;
                    _focused = false;
                }

                return;
            }

            // 枠の中央（ビューポート座標）と高さの割合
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

            float fov = Mathf.Lerp(HomeFov, TrainingFov, Ease(_focus));
            // キャラ（葉っぱ・舟込みで高さ約 2.6）が枠の高さの 6 割に収まる距離
            float distance = Mathf.Clamp(2.6f / (0.6f * height * 2f * Mathf.Tan(TrainingFov * 0.5f * Mathf.Deg2Rad)), 5f, 18f);
            var lookAt = TrainingSpot + Vector3.up * 1.15f;
            var position = lookAt + new Vector3(0f, 0.42f, -1f).normalized * distance;
            float e = Ease(_focus);
            camera.transform.position = Vector3.Lerp(HomeCameraPosition, position, e);
            camera.fieldOfView = fov;

            // カメラを少し振って、キャラが枠の中央に映るようにする（視野角が狭いので歪みはほぼ出ない）
            float tanV = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * camera.aspect;
            float yaw = -Mathf.Atan((center.x * 2f - 1f) * tanH) * Mathf.Rad2Deg * e;
            float pitch = Mathf.Atan((center.y * 2f - 1f) * tanV) * Mathf.Rad2Deg * e;
            var look = Quaternion.LookRotation(Vector3.Lerp(HomeCameraLookAt, lookAt, e) - camera.transform.position, Vector3.up);
            camera.transform.rotation = look * Quaternion.Euler(pitch, yaw, 0f);
            _focused = true;
        }

        private static float Ease(float t) => t * t * (3f - 2f * t);

        /// <summary>葉っぱたちが池でのんびり過ごす（03 §2: 眠る・水に浮く・他キャラと話す などの代わり）。</summary>
        private void Wander()
        {
            for (int i = 0; i < _leaves.Count; i++)
            {
                var (angle, speed, radius) = _paths[i];
                angle += speed * Time.deltaTime * (i % 2 == 0 ? 1f : -1f);
                _paths[i] = (angle, speed, radius);
                var position = new Vector3(4 + Mathf.Cos(angle) * 4.5f * radius, 0.1f, 4 + Mathf.Sin(angle) * 2.8f * radius);
                var forward = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle)) * (i % 2 == 0 ? 1f : -1f);
                _leaves[i].SetPose(position, forward);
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
            _leaves[index].SetExpression(moods[Random.Range(0, moods.Length)]);
            _moodTimers[index] = Random.Range(3f, 7f);
        }
    }
}
