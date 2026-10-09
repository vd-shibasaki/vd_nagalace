using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NagaRace.Presentation.App
{
    /// <summary>
    /// 文字・画像に上下のグラデーションを付ける（順位の大きな数字など）。
    /// 頂点カラーに掛けるので、Outline / Shadow より前に付ける（後ろの効果の色は変えない）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiGradient : BaseMeshEffect
    {
        [SerializeField] private Color _top = Color.white;
        [SerializeField] private Color _bottom = Color.gray;

        public void Set(Color top, Color bottom)
        {
            _top = top;
            _bottom = bottom;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var vertices = new List<UIVertex>();
            vh.GetUIVertexStream(vertices);
            float min = float.MaxValue;
            float max = float.MinValue;
            foreach (var v in vertices)
            {
                min = Mathf.Min(min, v.position.y);
                max = Mathf.Max(max, v.position.y);
            }

            float height = Mathf.Max(1e-3f, max - min);
            for (int i = 0; i < vertices.Count; i++)
            {
                var v = vertices[i];
                var c = Color.Lerp(_bottom, _top, (v.position.y - min) / height);
                v.color = c * (Color)v.color;
                vertices[i] = v;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(vertices);
        }
    }
}
