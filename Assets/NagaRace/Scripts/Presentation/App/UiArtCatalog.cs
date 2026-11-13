using UnityEngine;

namespace NagaRace.Presentation.App
{
    /// <summary>
    /// UI 素材の一覧（定義データ。プレイヤーの状態は持たない）。
    /// 素材は Tools/make_ui_art.py が描いた Art/Textures/UI/ui_*.png。空の欄は UiSprites がコードで描いた仮素材を使う。
    /// AppBootstrap / RacePresenter が SerializeField で受け取り、UiSprites.Art に渡す（Resources に依存しない）。
    /// </summary>
    [CreateAssetMenu(menuName = "NagaRace/UI Art Catalog", fileName = "UiArt")]
    public sealed class UiArtCatalog : ScriptableObject
    {
        [Header("板・ボタン（9スライス）")]
        [SerializeField] private Sprite _rounded;
        [SerializeField] private Sprite _roundedSmall;
        [SerializeField] private Sprite _card;
        [SerializeField] private Sprite _glass;
        [SerializeField] private Sprite _glassRim;
        [SerializeField] private Sprite _buttonFill;
        [SerializeField] private Sprite _buttonFrame;
        [SerializeField] private Sprite _buttonFrameLight;
        [SerializeField] private Sprite _pill;
        [SerializeField] private Sprite _tab;
        [SerializeField] private Sprite _bubble;
        [SerializeField] private Sprite _bubbleTail;
        [SerializeField] private Sprite _minimapFrame;

        [Header("HUD")]
        [SerializeField] private Sprite _clock;
        [SerializeField] private Sprite _rankSlot;
        [SerializeField] private Sprite _rankSlotBack;
        [SerializeField] private Sprite _medalGold;
        [SerializeField] private Sprite _medalSilver;
        [SerializeField] private Sprite _medalBronze;
        [SerializeField] private Sprite _medalPlain;
        [SerializeField] private Sprite _furnaceRing;
        [SerializeField] private Sprite _furnaceCore;
        [SerializeField] private Sprite _furnaceGloss;
        [SerializeField] private Sprite _furnaceEmblem;
        [SerializeField] private Sprite _furnacePlate;
        [SerializeField] private Sprite _laurel;
        [SerializeField] private Sprite _logo;

        [Header("アイコン")]
        [SerializeField] private Sprite[] _weather = new Sprite[5];
        [SerializeField] private Sprite[] _risk = new Sprite[4];
        [SerializeField] private Sprite[] _grade = new Sprite[5];
        [SerializeField] private Sprite[] _wound = new Sprite[5];
        [SerializeField] private Sprite _koishi;
        [SerializeField] private Sprite _navHome;
        [SerializeField] private Sprite _navTraining;
        [SerializeField] private Sprite _navTournament;
        [SerializeField] private Sprite _navLeaf;
        [SerializeField] private Sprite _navTree;

        [Header("ならしの絵（Tools/blender/make_training_cards.py）")]
        [SerializeField] private TrainingArt[] _training = new TrainingArt[0];

        public Sprite Rounded => _rounded;
        public Sprite RoundedSmall => _roundedSmall;
        public Sprite Card => _card;
        public Sprite Glass => _glass;
        public Sprite GlassRim => _glassRim;
        public Sprite ButtonFill => _buttonFill;
        public Sprite ButtonFrame => _buttonFrame;
        public Sprite ButtonFrameLight => _buttonFrameLight;
        public Sprite Pill => _pill;
        public Sprite Tab => _tab;
        public Sprite Bubble => _bubble;
        public Sprite BubbleTail => _bubbleTail;
        public Sprite MinimapFrame => _minimapFrame;
        public Sprite Clock => _clock;
        public Sprite RankSlot => _rankSlot;
        public Sprite RankSlotBack => _rankSlotBack;
        public Sprite MedalGold => _medalGold;
        public Sprite MedalSilver => _medalSilver;
        public Sprite MedalBronze => _medalBronze;
        public Sprite MedalPlain => _medalPlain;
        public Sprite FurnaceRing => _furnaceRing;
        public Sprite FurnaceCore => _furnaceCore;
        public Sprite FurnaceGloss => _furnaceGloss;
        public Sprite FurnaceEmblem => _furnaceEmblem;
        public Sprite FurnacePlate => _furnacePlate;
        public Sprite Laurel => _laurel;
        public Sprite Logo => _logo;
        public Sprite Koishi => _koishi;
        public Sprite NavHome => _navHome;
        public Sprite NavTraining => _navTraining;
        public Sprite NavTournament => _navTournament;
        public Sprite NavLeaf => _navLeaf;
        public Sprite NavTree => _navTree;

        /// <summary>ならしのカードの絵（id は trainings.json の id）。なければ null。</summary>
        public Sprite Training(string trainingId)
        {
            if (_training == null || string.IsNullOrEmpty(trainingId)) return null;
            foreach (var entry in _training)
            {
                if (entry.Id == trainingId) return entry.Sprite;
            }

            return null;
        }

        /// <summary>天気（0 晴 / 1 曇 / 2 雨 / 3 大雨 / 4 風）。</summary>
        public Sprite Weather(int index) => At(_weather, index);

        /// <summary>危険度（0 安全 / 1 注意 / 2 危険 / 3 極危険）。</summary>
        public Sprite Risk(int index) => At(_risk, index);

        /// <summary>格（0 新葉戦 / 1 地方 / 2 重賞 / 3 G1 / 4 MOST HIGHER RIVER）。</summary>
        public Sprite Grade(int index) => At(_grade, index);

        /// <summary>傷みの5段階（0 元気 … 4 限界）。</summary>
        public Sprite Wound(int index) => At(_wound, index);

        private static Sprite At(Sprite[] sprites, int index)
        {
            if (sprites == null || index < 0 || index >= sprites.Length) return null;
            return sprites[index];
        }
    }

    /// <summary>ならしの id と絵の組。</summary>
    [System.Serializable]
    public struct TrainingArt
    {
        [SerializeField] private string _id;
        [SerializeField] private Sprite _sprite;

        public TrainingArt(string id, Sprite sprite)
        {
            _id = id;
            _sprite = sprite;
        }

        public string Id => _id;
        public Sprite Sprite => _sprite;
    }
}
