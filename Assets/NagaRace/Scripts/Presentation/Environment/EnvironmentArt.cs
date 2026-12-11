using UnityEngine;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 背景モジュールのモデルを MeshBuilder に置く窓口。Catalog が無い・key が無いときは false を返し、
    /// 呼び出し側は今までどおりコードで形を作る（仮の形に戻るだけで、景色の配置は変わらない）。
    /// Catalog は RacePresenter / AppBootstrap が SerializeField で受け取ったものを、景色を作る前に入れる。
    ///
    /// モデルの約束（Tools/blender/make_environment.py）:
    /// - 原点は接地面の中心。+Y が上、+Z が正面。1 = 1 m（ゲーム内の大きさ）
    /// - 岩・山・丘は「中心が原点・半径 1」。置く側の size（半径）をそのまま掛ける
    /// - 水車は軸の中心が原点（軸は X）。柵は 8.6 m・太鼓橋は 21 m（Z 方向）・門は柱の間 15 m（X 方向）で作ってあり、伸ばして使う
    /// </summary>
    public static class EnvironmentArt
    {
        public static EnvironmentArtCatalog Catalog { get; set; }

        public const float FenceLength = 8.6f;
        public const float BridgeSpan = 21f;
        public const float BridgeRise = 6.8f;
        public const float GateWidth = 15f;
        public const float ToriiWidth = 5.2f;
        public const float ToriiHeight = 5.6f;
        public const float BankWallLength = 4f;

        /// <summary>草・花・茂み・柵などの細かい物のレイヤー。カメラから DetailCullDistance より遠いと描かない（スマホの負荷を下げる）。</summary>
        public const int DetailLayer = 30;
        public const float DetailCullDistance = 150f;

        /// <summary>カメラに細かい物の描画距離を設定する。</summary>
        public static void ConfigureCamera(Camera camera)
        {
            if (camera == null) return;
            var distances = camera.layerCullDistances;
            distances[DetailLayer] = DetailCullDistance;
            camera.layerCullDistances = distances;
            camera.layerCullSpherical = true;
        }

#if UNITY_EDITOR
        /// <summary>置いたモデルの tris の合計（重さの調整用。Editor のみ）。</summary>
        public static readonly System.Collections.Generic.Dictionary<string, long> PlacedTris = new System.Collections.Generic.Dictionary<string, long>();
#endif

        /// <summary>モデルを置かない場所（水平の円: x, z, 半径）。実況席のまわりに木や灯籠が重ならないようにする。</summary>
        private static readonly System.Collections.Generic.List<Vector3> Reserved = new System.Collections.Generic.List<Vector3>();

        /// <summary>この円の中にはモデルを置かない（ClearReserved まで有効）。</summary>
        public static void Reserve(Vector3 center, float radius) => Reserved.Add(new Vector3(center.x, center.z, radius));

        public static void ClearReserved() => Reserved.Clear();

        /// <summary>置かない場所の中か。</summary>
        public static bool IsReserved(Vector3 position)
        {
            foreach (var r in Reserved)
            {
                float dx = position.x - r.x;
                float dz = position.z - r.y;
                if (dx * dx + dz * dz < r.z * r.z) return true;
            }

            return false;
        }

        public static bool Has(string key) => Catalog != null && Catalog.Count(key) > 0;

        public static int Count(string key) => Catalog != null ? Catalog.Count(key) : 0;

        /// <summary>key のモデルを置く。無ければ false（何もしない）。</summary>
        public static bool Place(MeshBuilder b, string key, int variant, Vector3 position, Quaternion rotation, Vector3 scale, Color? tint = null)
        {
            if (Catalog == null) return false;
            var mesh = Catalog.Get(key, variant);
            if (mesh == null) return false;
            // 置かない場所なら、置いたことにして何もしない（呼び出し側が仮の形を作らないように true を返す）
            if (IsReserved(position)) return true;
            b.AddMesh(mesh, Matrix4x4.TRS(position, rotation, scale), tint ?? Color.white);
#if UNITY_EDITOR
            PlacedTris.TryGetValue(key, out long n);
            PlacedTris[key] = n + (long)mesh.GetIndexCount(0) / 3;
#endif
            return true;
        }

        public static bool Place(MeshBuilder b, string key, System.Random random, Vector3 position, Quaternion rotation, float scale, Color? tint = null)
        {
            if (!Has(key)) return false;
            return Place(b, key, random.Next(1000), position, rotation, Vector3.one * scale, tint);
        }

        /// <summary>水平の向き（y を 0 にして正規化）。0 なら +Z。</summary>
        public static Quaternion Facing(Vector3 forward)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) return Quaternion.identity;
            return Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        /// <summary>ランダムな水平の向き。</summary>
        public static Quaternion RandomYaw(System.Random random) => Quaternion.Euler(0f, random.Next(360), 0f);
    }
}
