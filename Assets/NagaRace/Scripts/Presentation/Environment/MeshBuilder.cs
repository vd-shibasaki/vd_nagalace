using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NagaRace.Presentation.Environment
{
    /// <summary>
    /// 手続き的にメッシュを組み立てる（頂点カラーで色を付ける。テクスチャは使わない）。
    /// 草木・岩・地形などをまとめて1つのメッシュにし、描画の回数を減らす。
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _uv0 = new List<Vector2>();
        private readonly List<Vector2> _uv1 = new List<Vector2>();
        /// <summary>uv2 は使うときだけ（水面の岸からの距離など）。使わないメッシュでは書き出さない。</summary>
        private readonly List<Vector2> _uv2 = new List<Vector2>();
        private bool _hasUv2;
        /// <summary>uv3 も使うときだけ（水面の流れの遅さなど）。</summary>
        private readonly List<Vector2> _uv3 = new List<Vector2>();
        private bool _hasUv3;
        private readonly List<int> _triangles = new List<int>();

        public int VertexCount => _vertices.Count;

        public int AddVertex(Vector3 position, Vector3 normal, Color color, Vector2 uv0 = default, Vector2 uv1 = default)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _colors.Add(color);
            _uv0.Add(uv0);
            _uv1.Add(uv1);
            _uv2.Add(default);
            _uv3.Add(default);
            return _vertices.Count - 1;
        }

        public int AddVertex(Vector3 position, Vector3 normal, Color color, Vector2 uv0, Vector2 uv1, Vector2 uv2)
        {
            int i = AddVertex(position, normal, color, uv0, uv1);
            _uv2[i] = uv2;
            _hasUv2 = true;
            return i;
        }

        public int AddVertex(Vector3 position, Vector3 normal, Color color, Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            int i = AddVertex(position, normal, color, uv0, uv1, uv2);
            _uv3[i] = uv3;
            _hasUv3 = true;
            return i;
        }

        public void AddTriangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        /// <summary>面ごとに法線を分けた三角形（ローポリの角を見せる）。</summary>
        public void AddFlatTriangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int i = AddVertex(a, n, color);
            AddVertex(b, n, color);
            AddVertex(c, n, color);
            AddTriangle(i, i + 1, i + 2);
        }

        /// <summary>
        /// ゆるく丸い塊（少しゆがめた正二十面体を1回分割）。岩・木の葉の塊・茂みに使う。
        /// jitter は形のでこぼこ（0 で球）。topColor は上を向いた面の色（苔・日の当たる葉）。
        /// </summary>
        public void AddBlob(Vector3 center, Vector3 size, Quaternion rotation, Color color, Color topColor, float jitter, System.Random random, bool smooth = false)
        {
            var (verts, faces) = Icosphere();
            var offsets = new float[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                offsets[i] = 1f + ((float)random.NextDouble() * 2f - 1f) * jitter;
            }

            var world = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i] * offsets[i];
                world[i] = center + rotation * new Vector3(v.x * size.x, v.y * size.y, v.z * size.z);
            }

            if (smooth)
            {
                int start = _vertices.Count;
                for (int i = 0; i < verts.Count; i++)
                {
                    var n = (rotation * new Vector3(verts[i].x / size.x, verts[i].y / size.y, verts[i].z / size.z)).normalized;
                    AddVertex(world[i], n, Color.Lerp(color, topColor, Mathf.Clamp01(n.y * 1.4f - 0.2f)));
                }

                foreach (var f in faces) AddTriangle(start + f.x, start + f.y, start + f.z);
                return;
            }

            foreach (var f in faces)
            {
                var a = world[f.x];
                var b = world[f.y];
                var c = world[f.z];
                var n = Vector3.Cross(b - a, c - a).normalized;
                AddFlatTriangle(a, b, c, Color.Lerp(color, topColor, Mathf.Clamp01(n.y * 1.4f - 0.2f)));
            }
        }

        /// <summary>四角形（4点は周回順）。outward の向きが表になるよう、必要なら向きを反転する。</summary>
        public void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outward, Color color)
        {
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), outward) < 0f)
            {
                (p1, p3) = (p3, p1);
            }

            AddFlatTriangle(p0, p1, p2, color);
            AddFlatTriangle(p0, p2, p3, color);
        }

        /// <summary>直方体（板・柱・梁）。size は回転前の幅・高さ・奥行き。topColor は上面の色。</summary>
        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation, Color color, Color? topColor = null)
        {
            var x = rotation * Vector3.right * (size.x / 2f);
            var y = rotation * Vector3.up * (size.y / 2f);
            var z = rotation * Vector3.forward * (size.z / 2f);
            var top = topColor ?? color;
            AddQuad(center + y - x - z, center + y - x + z, center + y + x + z, center + y + x - z, y, top);
            AddQuad(center - y - x - z, center - y + x - z, center - y + x + z, center - y - x + z, -y, color * 0.8f);
            AddQuad(center + x - y - z, center + x + y - z, center + x + y + z, center + x - y + z, x, color);
            AddQuad(center - x - y - z, center - x - y + z, center - x + y + z, center - x + y - z, -x, color);
            AddQuad(center + z - x - y, center + z + x - y, center + z + x + y, center + z - x + y, z, color);
            AddQuad(center - z - x - y, center - z - x + y, center - z + x + y, center - z + x - y, -z, color);
        }

        /// <summary>円柱（幹・杭）。下端の中心 bottom から上へ。</summary>
        public void AddCylinder(Vector3 bottom, float radiusBottom, float radiusTop, float height, int sides, Color color)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                var b0 = bottom + d0 * radiusBottom;
                var b1 = bottom + d1 * radiusBottom;
                var t0 = bottom + Vector3.up * height + d0 * radiusTop;
                var t1 = bottom + Vector3.up * height + d1 * radiusTop;
                AddFlatTriangle(b0, t0, t1, color);
                AddFlatTriangle(b0, t1, b1, color);
            }
        }

        /// <summary>円錐（針葉樹・葦の穂）。</summary>
        public void AddCone(Vector3 bottom, float radius, float height, int sides, Color color, Color tipColor)
        {
            var tip = bottom + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = bottom + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
                var p1 = bottom + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                var n = Vector3.Cross(tip - p0, p1 - p0).normalized;
                if (n.y < 0) n = -n;
                int s = AddVertex(p0, n, color);
                AddVertex(tip, n, tipColor);
                AddVertex(p1, n, color);
                AddTriangle(s, s + 1, s + 2);
            }
        }

        private sealed class MeshData
        {
            public Vector3[] Vertices;
            public Vector3[] Normals;
            public Color[] Colors;
            public int[] Triangles;
        }

        private static readonly Dictionary<Mesh, MeshData> MeshCache = new Dictionary<Mesh, MeshData>();

        /// <summary>
        /// 読み込んだモデル（頂点カラーのメッシュ。Read/Write 可）を、matrix で置いて足す。
        /// 色に tint を掛ける。同じモデルを何百回置いても1つのメッシュにまとまり、描画の回数は増えない。
        /// </summary>
        public void AddMesh(Mesh mesh, Matrix4x4 matrix, Color tint)
        {
            if (!MeshCache.TryGetValue(mesh, out var data))
            {
                data = new MeshData
                {
                    Vertices = mesh.vertices,
                    Normals = mesh.normals,
                    Colors = mesh.colors,
                    Triangles = mesh.triangles,
                };
                MeshCache[mesh] = data;
            }

            int start = _vertices.Count;
            bool hasNormals = data.Normals != null && data.Normals.Length == data.Vertices.Length;
            bool hasColors = data.Colors != null && data.Colors.Length == data.Vertices.Length;
            // 伸び縮みしても法線が正しく向くよう、逆転置行列で回す
            var normalMatrix = matrix.inverse.transpose;
            for (int i = 0; i < data.Vertices.Length; i++)
            {
                var n = hasNormals ? normalMatrix.MultiplyVector(data.Normals[i]).normalized : Vector3.up;
                var c = hasColors ? data.Colors[i] : Color.white;
                _vertices.Add(matrix.MultiplyPoint3x4(data.Vertices[i]));
                _normals.Add(n);
                _colors.Add(new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, 1f));
                _uv0.Add(default);
                _uv1.Add(default);
                _uv2.Add(default);
                _uv3.Add(default);
            }

            // 裏返す変換（どれかの軸が負の大きさ）なら三角形の向きも反転する
            bool flip = matrix.determinant < 0f;
            var tris = data.Triangles;
            for (int i = 0; i < tris.Length; i += 3)
            {
                if (flip) AddTriangle(start + tris[i], start + tris[i + 2], start + tris[i + 1]);
                else AddTriangle(start + tris[i], start + tris[i + 1], start + tris[i + 2]);
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv0);
            mesh.SetUVs(1, _uv1);
            if (_hasUv2 || _hasUv3) mesh.SetUVs(2, _uv2);
            if (_hasUv3) mesh.SetUVs(3, _uv3);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>ビルダーの中身をメッシュにして GameObject を作る。中身が空なら null。</summary>
        public GameObject ToGameObject(string name, Transform parent, Material material, bool castShadows = true)
        {
            if (_vertices.Count == 0) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Build(name);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static List<Vector3> _icoVerts;
        private static List<Vector3Int> _icoFaces;

        private static (List<Vector3>, List<Vector3Int>) Icosphere()
        {
            if (_icoVerts != null) return (_icoVerts, _icoFaces);

            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            var faces = new List<Vector3Int>
            {
                new Vector3Int(0, 11, 5), new Vector3Int(0, 5, 1), new Vector3Int(0, 1, 7), new Vector3Int(0, 7, 10), new Vector3Int(0, 10, 11),
                new Vector3Int(1, 5, 9), new Vector3Int(5, 11, 4), new Vector3Int(11, 10, 2), new Vector3Int(10, 7, 6), new Vector3Int(7, 1, 8),
                new Vector3Int(3, 9, 4), new Vector3Int(3, 4, 2), new Vector3Int(3, 2, 6), new Vector3Int(3, 6, 8), new Vector3Int(3, 8, 9),
                new Vector3Int(4, 9, 5), new Vector3Int(2, 4, 11), new Vector3Int(6, 2, 10), new Vector3Int(8, 6, 7), new Vector3Int(9, 8, 1),
            };

            // 1回分割して丸みを出す
            var cache = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                if (cache.TryGetValue(key, out int index)) return index;
                verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
                cache[key] = verts.Count - 1;
                return verts.Count - 1;
            }

            var subdivided = new List<Vector3Int>();
            foreach (var f in faces)
            {
                int ab = Mid(f.x, f.y);
                int bc = Mid(f.y, f.z);
                int ca = Mid(f.z, f.x);
                subdivided.Add(new Vector3Int(f.x, ab, ca));
                subdivided.Add(new Vector3Int(f.y, bc, ab));
                subdivided.Add(new Vector3Int(f.z, ca, bc));
                subdivided.Add(new Vector3Int(ab, bc, ca));
            }

            _icoVerts = verts;
            _icoFaces = subdivided;
            return (_icoVerts, _icoFaces);
        }
    }
}
