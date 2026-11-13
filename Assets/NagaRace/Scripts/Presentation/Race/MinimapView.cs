using System.Collections.Generic;
using NagaRace.Domain.Race;
using NagaRace.Presentation.App;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.Race
{
    /// <summary>
    /// ミニマップ（03 §7 右上）。川の形をそのまま（縦横同じ縮尺で）描き、誰がどこにいるかを見せる。
    /// - 各出走者は「今の順位の数字が入った丸い印」。色は葉っぱの色。自キャラは大きく、黄色の縁取りと名前
    /// - 川の線は勝負所（金色）・悪所（灰色）で色を分ける（どこで葉脈炉を使うか判断できるように: 04 §8.6）
    /// </summary>
    public sealed class MinimapView
    {
        private const float Padding = 16f;
        private static readonly Color PrimeColor = new Color(1f, 0.78f, 0.25f);
        private static readonly Color PoorColor = new Color(0.62f, 0.64f, 0.66f);
        private static readonly Color PlayerRing = new Color(1f, 0.85f, 0.1f);

        private readonly RectTransform _root;
        private readonly RaceCourseGeometry _geometry;
        private readonly List<RectTransform> _markers = new List<RectTransform>();
        private readonly List<Text> _rankLabels = new List<Text>();
        private readonly int _playerIndex;
        private Vector2 _center;
        private float _scale = 1f;
        private float _angle;
        private Vector3 _origin;

        /// <param name="icons">キャラの顔アイコン（null の要素は色の丸）。</param>
        public MinimapView(RectTransform root, RaceCourseGeometry geometry, IReadOnlyList<Color> racerColors, int playerIndex, Font font = null, string playerName = null,
            IReadOnlyList<Sprite> icons = null)
        {
            _root = root;
            _geometry = geometry;
            _playerIndex = playerIndex;
            ComputeTransform();
            DrawCourse();

            font = font != null ? font : UiKit.Font;
            for (int i = 0; i < racerColors.Count; i++)
            {
                bool isPlayer = i == playerIndex;
                var icon = icons != null && i < icons.Count ? icons[i] : null;
                float size = icon != null ? (isPlayer ? 40f : 30f) : (isPlayer ? 26f : 19f);
                var holder = UiFactory.Rect($"Racer{i}", root, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * size);
                if (isPlayer)
                {
                    var ring = UiFactory.Panel("Ring", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (size + 7f), PlayerRing);
                    ring.sprite = UiSprites.Circle;
                }

                var body = UiFactory.Panel("Body", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * size, icon != null ? Color.white : racerColors[i]);
                body.sprite = UiSprites.Circle;
                body.gameObject.AddComponent<Outline>().effectColor = icon != null ? racerColors[i] : new Color(1f, 1f, 1f, 0.9f);
                if (icon != null)
                {
                    // 顔アイコン（丸からはみ出すくらい大きく）
                    var face = UiFactory.Rect("Icon", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), Vector2.one * size * 1.3f).gameObject.AddComponent<Image>();
                    face.sprite = icon;
                    face.preserveAspect = true;
                    face.raycastTarget = false;
                }

                // 順位の数字（アイコンありなら右下の小さなバッジ）
                var labelSize = icon != null ? Vector2.one * 18f : Vector2.one * size;
                var labelPosition = icon != null ? new Vector2(size * 0.42f, -size * 0.38f) : Vector2.zero;
                if (icon != null)
                {
                    var badge = UiFactory.Panel("Badge", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), labelPosition, labelSize, isPlayer ? PlayerRing : new Color(0.1f, 0.15f, 0.2f, 0.9f));
                    badge.sprite = UiSprites.Circle;
                }

                var label = UiFactory.Label("Rank", holder, font, icon != null ? 13 : (isPlayer ? 18 : 14), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), labelPosition, labelSize, icon != null && isPlayer ? new Color(0.3f, 0.15f, 0f) : Color.white);
                label.fontStyle = FontStyle.Bold;
                label.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.55f);
                _rankLabels.Add(label);

                if (isPlayer && !string.IsNullOrEmpty(playerName))
                {
                    // 顔アイコンは丸より大きく上にずれているので、その上に出す（顔に名前がかぶらないように）
                    float nameY = icon != null ? size * 0.15f + 8f : 4f;
                    var name = UiFactory.Label("Name", holder, font, 20, TextAnchor.LowerCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, nameY), new Vector2(140f, 26f), new Color(0.95f, 0.45f, 0.1f));
                    name.text = $"<b>{playerName}</b>";
                    name.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.95f);
                }

                _markers.Add(holder);
            }

            // 自キャラの印を最前面へ
            if (playerIndex >= 0 && playerIndex < _markers.Count) _markers[playerIndex].SetAsLastSibling();
        }

        /// <summary>位置と順位を更新する。順位の良い印ほど前面に出す（自キャラはいつも最前面）。</summary>
        public void UpdateDots(IReadOnlyList<Vector3> worldPositions, IReadOnlyList<RacerState> racers = null)
        {
            for (int i = 0; i < _markers.Count && i < worldPositions.Count; i++)
            {
                _markers[i].anchoredPosition = ToMap(worldPositions[i]);
                if (racers != null && i < racers.Count)
                {
                    var racer = racers[i];
                    _rankLabels[i].text = racer.IsRetired ? "×" : racer.Rank.ToString();
                }
            }

            if (racers == null) return;
            // 下位から順に並べ替えて、上位ほど前面へ
            for (int rank = racers.Count; rank >= 1; rank--)
            {
                for (int i = 0; i < racers.Count && i < _markers.Count; i++)
                {
                    if (racers[i].Rank == rank && i != _playerIndex) _markers[i].SetAsLastSibling();
                }
            }

            if (_playerIndex >= 0 && _playerIndex < _markers.Count) _markers[_playerIndex].SetAsLastSibling();
        }

        /// <summary>
        /// 川の形をゆがめずに枠へ収める。始点→終点が左→右になるよう回し、縦横同じ縮尺で中央に置く。
        /// </summary>
        private void ComputeTransform()
        {
            var points = new List<Vector3>();
            foreach (var segment in _geometry.Course.Segments)
            {
                for (int i = 0; i <= 12; i++) points.Add(_geometry.Point(segment, segment.Length * i / 12.0, 0f));
            }

            var start = _geometry.Center(0);
            var end = _geometry.Center(1);
            var dir = new Vector2(end.x - start.x, end.z - start.z);
            _angle = dir.sqrMagnitude > 1e-4f ? Mathf.Atan2(dir.y, dir.x) : 0f;
            _origin = start;

            float minU = float.MaxValue, maxU = float.MinValue, minV = float.MaxValue, maxV = float.MinValue;
            foreach (var p in points)
            {
                var q = Rotate(p);
                minU = Mathf.Min(minU, q.x);
                maxU = Mathf.Max(maxU, q.x);
                minV = Mathf.Min(minV, q.y);
                maxV = Mathf.Max(maxV, q.y);
            }

            var size = _root.rect.size - Vector2.one * Padding * 2f;
            float rangeU = Mathf.Max(1f, maxU - minU);
            float rangeV = Mathf.Max(1f, maxV - minV);
            _scale = Mathf.Min(size.x / rangeU, size.y / rangeV);
            _center = new Vector2((minU + maxU) / 2f, (minV + maxV) / 2f);
        }

        private Vector2 Rotate(Vector3 world)
        {
            float x = world.x - _origin.x;
            float z = world.z - _origin.z;
            float c = Mathf.Cos(-_angle);
            float s = Mathf.Sin(-_angle);
            return new Vector2(x * c - z * s, x * s + z * c);
        }

        private void DrawCourse()
        {
            foreach (var segment in _geometry.Course.Segments)
            {
                const int samples = 14;
                var color = segment.FurnaceZone == FurnaceZone.Prime ? PrimeColor : segment.FurnaceZone == FurnaceZone.Poor ? PoorColor : WaterColor(segment);
                float thickness = segment.FurnaceZone == FurnaceZone.Prime ? 7f : 5f;
                var previous = ToMap(_geometry.Point(segment, 0, 0f));
                for (int i = 1; i <= samples; i++)
                {
                    var current = ToMap(_geometry.Point(segment, segment.Length * i / samples, 0f));
                    UiFactory.Line($"Course {segment.Id} {i}", _root, previous, current, thickness, color);
                    previous = current;
                }
            }

            var startPoint = ToMap(_geometry.Center(0));
            UiFactory.Panel("Start", _root, Vector2.zero, new Vector2(0.5f, 0.5f), startPoint, new Vector2(5f, 18f), new Color(0.3f, 0.62f, 0.85f));
            var goal = _geometry.Course.GoalSegment;
            var goalPoint = ToMap(_geometry.Point(goal, goal.Length, 0f));
            var flag = UiFactory.Panel("Goal", _root, Vector2.zero, new Vector2(0.5f, 0.5f), goalPoint, new Vector2(14f, 14f), new Color(0.95f, 0.55f, 0.22f));
            flag.sprite = UiSprites.Star;
        }

        /// <summary>ワールド座標 → ミニマップ内座標（左下原点）。</summary>
        private Vector2 ToMap(Vector3 world)
        {
            var q = (Rotate(world) - _center) * _scale;
            var size = _root.rect.size;
            // 流れは左→右。流れに向かって右の岸が下になる
            return new Vector2(size.x / 2f + q.x, size.y / 2f + q.y);
        }

        public static Color WaterColor(FlowSegment segment)
        {
            if (segment.HasTag(SegmentTags.Waterfall)) return new Color(0.82f, 0.92f, 1f);
            if (segment.HasTag(SegmentTags.Whirlpool)) return new Color(0.38f, 0.36f, 0.70f);
            if (segment.HasTag(SegmentTags.Rapid)) return new Color(0.50f, 0.80f, 0.97f);
            if (segment.HasTag(SegmentTags.Narrow) || segment.HasTag(SegmentTags.Shortcut)) return new Color(0.35f, 0.58f, 0.62f);
            return new Color(0.26f, 0.55f, 0.85f);
        }
    }
}
