using System;
using System.Collections.Generic;
using UnityEngine;

namespace NagaRace.Presentation.Characters
{
    /// <summary>葉っぱ（冠）の形。仮モデルの形を決める（正式モデルに差し替えたら使わない）。</summary>
    public enum LeafShape
    {
        Maple,
        Ginkgo,
        Lotus,
        Sakura,
        Acorn,
        /// <summary>悪葉っぱの、とげとげした葉。</summary>
        Spiky,
    }

    /// <summary>1体分の見た目（種族と見た目の違い）。</summary>
    [Serializable]
    public sealed class CharacterLook
    {
        [SerializeField] private string _key;
        [SerializeField] private string _speciesId;
        [SerializeField] private string _displayName;
        [SerializeField] private Texture2D _face;
        [SerializeField] private Sprite _icon;
        [SerializeField] private Color _skin = Color.white;
        [SerializeField] private Color _leaf = Color.green;
        [SerializeField] private LeafShape _shape;
        [Tooltip("正式モデル（Blender で作った FBX。子に Body と Face のメッシュ）。空なら仮モデル（_shape の形）で組み立てる")]
        [SerializeField] private GameObject _model;
        [Tooltip("正式モデルの大きさの倍率（仮モデルの体の大きさに合わせる）")]
        [SerializeField] private float _modelScale = 1f;
        [Tooltip("正式モデルの色のテクスチャ（Blender で焼いたもの。A = 葉脈）。空なら頂点カラー")]
        [SerializeField] private Texture2D _modelTexture;
        [Tooltip("正式モデルの動き（Idle / Walk / Happy / Hurt の Animator Controller）。空なら動かさない")]
        [SerializeField] private RuntimeAnimatorController _motion;

        public string Key => _key;
        public string SpeciesId => _speciesId;
        public string DisplayName => _displayName;
        /// <summary>表情テクスチャ（4×4 マス）。</summary>
        public Texture2D Face => _face;
        /// <summary>UI 用の全身アイコン（順位表・ミニマップ・リザルト）。</summary>
        public Sprite Icon => _icon;
        /// <summary>顔・体の地の色。</summary>
        public Color Skin => _skin;
        /// <summary>葉っぱの色（UI のキャラ色にも使う）。</summary>
        public Color Leaf => _leaf;
        public LeafShape Shape => _shape;
        /// <summary>正式モデル。null なら仮モデル。</summary>
        public GameObject Model => _model;
        public float ModelScale => _modelScale <= 0f ? 1f : _modelScale;
        public Texture2D ModelTexture => _modelTexture;
        public RuntimeAnimatorController Motion => _motion;
    }

    /// <summary>
    /// 種族ごとの見た目の定義（定義データ。プレイヤーの状態は持たない）。
    /// 1つの種族に複数の見た目がある場合（悪葉っぱなど）は、個体の id から決まった1つを選ぶ。
    /// </summary>
    [CreateAssetMenu(menuName = "NagaRace/Character Visual Catalog", fileName = "CharacterVisuals")]
    public sealed class CharacterVisualCatalog : ScriptableObject
    {
        [SerializeField] private List<CharacterLook> _looks = new List<CharacterLook>();
        [Tooltip("正式モデル用のマテリアル（NagaRace/CharacterSoft）")]
        [SerializeField] private Material _modelMaterial;
        [Tooltip("葉の舟の正式モデル（全キャラ共通）。空ならコードで作った舟")]
        [SerializeField] private GameObject _boatModel;

        public IReadOnlyList<CharacterLook> Looks => _looks;
        public Material ModelMaterial => _modelMaterial;
        public GameObject BoatModel => _boatModel;

        /// <summary>種族と個体 id から見た目を選ぶ。見つからなければ先頭（なければ null）。</summary>
        public CharacterLook Find(string speciesId, string characterId = null)
        {
            var candidates = new List<CharacterLook>();
            foreach (var look in _looks)
            {
                if (look.SpeciesId == speciesId) candidates.Add(look);
            }

            if (candidates.Count == 0) return _looks.Count > 0 ? _looks[0] : null;
            if (candidates.Count == 1) return candidates[0];
            return candidates[StableIndex(characterId, candidates.Count)];
        }

        /// <summary>見た目の key（akane など）で探す。</summary>
        public CharacterLook FindByKey(string key)
        {
            foreach (var look in _looks)
            {
                if (look.Key == key) return look;
            }

            return null;
        }

        /// <summary>実行ごとに変わらない文字列ハッシュ（string.GetHashCode は実行ごとに変わり得るため使わない）。</summary>
        private static int StableIndex(string id, int count)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            uint hash = 2166136261;
            foreach (char c in id)
            {
                hash = (hash ^ c) * 16777619;
            }

            return (int)(hash % (uint)count);
        }
    }
}
