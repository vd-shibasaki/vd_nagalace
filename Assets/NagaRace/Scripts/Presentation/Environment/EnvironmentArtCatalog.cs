using System;
using System.Collections.Generic;
using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 背景モジュール（Blender で作った頂点カラーのモデル）の一覧（定義データ。プレイヤーの状態は持たない）。
    /// key ごとに見た目違いのメッシュを並べる。中身は Editor の NagaRace/Setup/Build Environment Art が
    /// Assets/NagaRace/Art/Models/Environment/env_&lt;key&gt;[_番号].fbx から作る（Tools/blender/make_environment.py）。
    /// </summary>
    [CreateAssetMenu(menuName = "NagaRace/Environment Art Catalog", fileName = "EnvironmentArt")]
    public sealed class EnvironmentArtCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [SerializeField] private string _key;
            [SerializeField] private List<Mesh> _variants = new List<Mesh>();

            public Entry(string key, List<Mesh> variants)
            {
                _key = key;
                _variants = variants;
            }

            public string Key => _key;
            public IReadOnlyList<Mesh> Variants => _variants;
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        private Dictionary<string, Entry> _lookup;

        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>key の見た目違いの数（なければ 0）。</summary>
        public int Count(string key) => Find(key)?.Variants.Count ?? 0;

        /// <summary>key の variant 番目のメッシュ（番号は数で割った余り）。なければ null。</summary>
        public Mesh Get(string key, int variant)
        {
            var entry = Find(key);
            if (entry == null || entry.Variants.Count == 0) return null;
            int i = ((variant % entry.Variants.Count) + entry.Variants.Count) % entry.Variants.Count;
            return entry.Variants[i];
        }

        /// <summary>Editor から中身を作り直す。</summary>
        public void SetEntries(List<Entry> entries)
        {
            _entries = entries;
            _lookup = null;
        }

        private Entry Find(string key)
        {
            if (_lookup == null)
            {
                _lookup = new Dictionary<string, Entry>();
                foreach (var e in _entries)
                {
                    if (e != null && !string.IsNullOrEmpty(e.Key)) _lookup[e.Key] = e;
                }
            }

            return _lookup.TryGetValue(key, out var entry) ? entry : null;
        }

        private void OnValidate()
        {
            _lookup = null;
        }
    }
}
