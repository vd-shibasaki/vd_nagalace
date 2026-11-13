using System;
using System.Collections.Generic;
using NagaRace.Domain.Race;
using UnityEngine;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// Flow Graph（論理コース）を 3D の川へ配置する見た目専用のジオメトリ（04 §2「Flow Graph + Spline」の Spline 側）。
    ///
    /// - 中心線はコース進捗 0〜1 の関数。コースデータに手描きの中心線（path。Q-39）があればそれをなめらかにつなぎ、
    ///   無ければゆるい S 字に蛇行させる。どちらも少しずつ下る
    /// - 分岐区間の各経路は、分岐点と合流点で中心線に戻る「膨らみ」で左右へずらす
    /// - 単位はメートル（1 unit = 1 m）
    ///
    /// レースの勝敗には一切影響しない。正式コースのアート差替え時は、このクラスを手置きの Spline に置き換える。
    /// </summary>
    public sealed class RaceCourseGeometry
    {
        [Serializable]
        public sealed class Settings
        {
            [SerializeField] private float _meanderAmplitude = 26f;
            [SerializeField] private float _meanderWavelength = 650f;
            [SerializeField] private float _dropPerMeter;
            [SerializeField] private float _branchSpacing = 22f;
            [SerializeField] private float _widthBlendMeters = 12f;

            public float MeanderAmplitude => _meanderAmplitude;
            public float MeanderWavelength => _meanderWavelength;
            public float DropPerMeter => _dropPerMeter;
            public float BranchSpacing => _branchSpacing;
            public float WidthBlendMeters => _widthBlendMeters;
        }

        private readonly Settings _settings;
        private readonly Dictionary<FlowSegment, float> _branchOffset = new Dictionary<FlowSegment, float>();
        private readonly Dictionary<FlowSegment, Vector2> _section = new Dictionary<FlowSegment, Vector2>();
        private readonly Dictionary<FlowSegment, FlowSegment> _predecessor = new Dictionary<FlowSegment, FlowSegment>();
        /// <summary>手描きの中心線を等間隔に並べ直した点（コースの距離に合わせて縮めた後）。無ければ null。</summary>
        private readonly Vector2[] _path;

        public RaceCourseGeometry(RaceCourse course, Settings settings)
        {
            Course = course ?? throw new ArgumentNullException(nameof(course));
            _settings = settings ?? new Settings();
            Length = (float)course.Distance;
            _path = BuildPath(course.Path, Length);

            foreach (var segment in course.Segments)
            {
                foreach (var s in course.Segments)
                {
                    if (s.EndNode == segment.StartNode && segment != course.StartSegment)
                    {
                        _predecessor[segment] = s;
                        break;
                    }
                }
            }

            foreach (var segment in course.Segments)
            {
                _section[segment] = FindSection(segment);
                _branchOffset[segment] = FindBranchOffset(segment);
            }
        }

        public RaceCourse Course { get; }

        /// <summary>中心線の Z 方向の長さ（m）。</summary>
        public float Length { get; }

        public Vector3 Center(double progress)
        {
            if (_path != null)
            {
                float s = Mathf.Clamp01((float)progress) * (_path.Length - 1);
                int i = Mathf.Min(_path.Length - 2, Mathf.FloorToInt(s));
                var p = Vector2.Lerp(_path[i], _path[i + 1], s - i);
                return new Vector3(p.x, -(float)progress * Length * _settings.DropPerMeter, p.y);
            }

            float z = (float)progress * Length;
            float x = _settings.MeanderAmplitude * Mathf.Sin(2f * Mathf.PI * z / _settings.MeanderWavelength);
            float y = -z * _settings.DropPerMeter;
            return new Vector3(x, y, z);
        }

        public Vector3 Tangent(double progress)
        {
            const double delta = 0.001;
            var a = Center(Math.Max(0, progress - delta));
            var b = Center(Math.Min(1, progress + delta));
            var t = b - a;
            return t.sqrMagnitude > 1e-6f ? t.normalized : Vector3.forward;
        }

        /// <summary>流れに対して右向きの水平ベクトル。</summary>
        public Vector3 Right(double progress)
        {
            var t = Tangent(progress);
            return new Vector3(t.z, 0f, -t.x).normalized;
        }

        /// <summary>分岐区間で経路を左右へずらす量（m）。分岐点・合流点では 0。</summary>
        public float BranchOffset(FlowSegment segment, double progress)
        {
            float offset = _branchOffset[segment];
            if (offset == 0f) return 0f;

            var section = _section[segment];
            float u = Mathf.InverseLerp(section.x, section.y, (float)progress);
            float bump = Mathf.SmoothStep(0f, 1f, u / 0.3f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.7f) / 0.3f));
            return offset * bump;
        }

        /// <summary>Segment 内の位置での川幅（m）。Segment の入口では直前の川幅から補間する。</summary>
        public float WidthAt(FlowSegment segment, double offsetInSegment)
        {
            float width = (float)segment.Width;
            if (_predecessor.TryGetValue(segment, out var previous) && offsetInSegment < _settings.WidthBlendMeters)
            {
                float t = (float)(offsetInSegment / _settings.WidthBlendMeters);
                width = Mathf.Lerp((float)previous.Width, width, Mathf.SmoothStep(0f, 1f, t));
            }

            return width;
        }

        /// <summary>Segment 内の位置と横位置（m）からワールド座標を求める。</summary>
        public Vector3 Point(FlowSegment segment, double offsetInSegment, float lateralMeters)
        {
            double progress = segment.ProgressAt(offsetInSegment);
            return Center(progress) + Right(progress) * (BranchOffset(segment, progress) + lateralMeters);
        }

        /// <summary>
        /// 出走者の正規化横位置（-1〜+1）をメートルへ換算した位置。
        /// ゴール後は見た目だけゴール線の先へ流れていく（全員がゴール線上に積み重ならないように）。
        /// </summary>
        /// <param name="restDistance">ゴール後に止まるまでに流れる距離（m）。着順ごとに変えて、止まった後に重ならないようにする。</param>
        public Vector3 RacerPosition(RacerState racer, float racerWidth, double secondsSinceFinish = 0, float restDistance = 30f)
        {
            float halfFree = Mathf.Max(0f, (WidthAt(racer.Segment, racer.Offset) - racerWidth) / 2f);
            var position = Point(racer.Segment, racer.Offset, (float)racer.Lateral * halfFree);
            if (racer.IsFinished && secondsSinceFinish > 0)
            {
                // 減速しながら restDistance 先まで流れる
                float drift = restDistance * (1f - Mathf.Exp(-(float)secondsSinceFinish * 0.5f));
                position += Tangent(1.0) * drift;
            }

            return position;
        }

        /// <summary>
        /// 手描きの中心線を Catmull-Rom でなめらかにつなぎ、2m 間隔に並べ直して、全長がコースの距離になるよう縮める。
        /// 始点を原点に、全体の向きが +Z（下流）になるよう回す（カメラ・遠景の向きを他のコースとそろえる）。
        /// </summary>
        private static Vector2[] BuildPath(IReadOnlyList<CoursePathPoint> points, float length)
        {
            if (points == null || points.Count < 2 || length <= 0f) return null;

            var control = new List<Vector2>();
            foreach (var p in points) control.Add(new Vector2((float)p.X, (float)p.Z));

            // なめらかにつなぐ（各区間を 12 分割）
            var dense = new List<Vector2>();
            for (int i = 0; i < control.Count - 1; i++)
            {
                var p0 = control[Mathf.Max(0, i - 1)];
                var p1 = control[i];
                var p2 = control[i + 1];
                var p3 = control[Mathf.Min(control.Count - 1, i + 2)];
                for (int k = 0; k < 12; k++)
                {
                    float t = k / 12f;
                    float t2 = t * t;
                    float t3 = t2 * t;
                    dense.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }

            dense.Add(control[control.Count - 1]);

            var cumulative = new float[dense.Count];
            for (int i = 1; i < dense.Count; i++) cumulative[i] = cumulative[i - 1] + Vector2.Distance(dense[i - 1], dense[i]);
            float total = cumulative[dense.Count - 1];
            if (total <= 0.01f) return null;

            // 始点→終点の向きを +Z にそろえ、始点を原点へ
            var dir = (dense[dense.Count - 1] - dense[0]).normalized;
            float angle = Mathf.Atan2(dir.x, dir.y);
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            float scale = length / total;

            int count = Mathf.Max(2, Mathf.CeilToInt(length / 2f) + 1);
            var result = new Vector2[count];
            int j = 0;
            for (int n = 0; n < count; n++)
            {
                float target = total * n / (count - 1);
                while (j < dense.Count - 2 && cumulative[j + 1] < target) j++;
                float span = cumulative[j + 1] - cumulative[j];
                float u = span > 1e-5f ? (target - cumulative[j]) / span : 0f;
                var q = Vector2.Lerp(dense[j], dense[j + 1], u) - dense[0];
                var rotated = new Vector2(q.x * cos - q.y * sin, q.x * sin + q.y * cos);
                result[n] = rotated * scale;
            }

            return result;
        }

        /// <summary>分岐を含む区間（前後の関節点の進捗）。分岐外の Segment は自分自身の範囲。</summary>
        private Vector2 FindSection(FlowSegment segment)
        {
            var first = segment;
            while (!Course.IsArticulationNode(first.StartNode) && _predecessor.TryGetValue(first, out var previous))
            {
                first = previous;
            }

            var last = segment;
            while (!Course.IsArticulationNode(last.EndNode) && last.Next.Count > 0)
            {
                last = last.Next[0];
            }

            return new Vector2((float)first.ProgressStart, (float)last.ProgressEnd);
        }

        private float FindBranchOffset(FlowSegment segment)
        {
            // 分岐点から出る兄弟 Segment の並び順で左右に振り分ける。分岐区間内の後続は先頭のずらしを引き継ぐ
            var head = segment;
            while (!Course.IsArticulationNode(head.StartNode) && _predecessor.TryGetValue(head, out var previous))
            {
                head = previous;
            }

            var siblings = new List<FlowSegment>();
            foreach (var s in Course.Segments)
            {
                if (s.StartNode == head.StartNode) siblings.Add(s);
            }

            if (siblings.Count <= 1) return 0f;

            // 太い（主流）方を中央寄りにするため、川幅の広い順に並べる
            siblings.Sort((a, b) => b.Width.CompareTo(a.Width));
            int index = siblings.IndexOf(head);
            float centered = index - (siblings.Count - 1) / 2f;
            return centered * _settings.BranchSpacing;
        }
    }
}
