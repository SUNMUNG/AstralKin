using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 글자 둘레 8방향에 1px 테두리를 그린다. Unity의 Outline은 대각선 4방향뿐이라
    /// 픽셀 글꼴에서 가로·세로 쪽에 틈이 생긴다. 밝은 바닥 위에서도 글자가 읽히게 쓴다.
    /// </summary>
    public class PixelOutline : BaseMeshEffect
    {
        public Color color = new Color32(1, 4, 33, 255);
        public float distance = 1f;

        static readonly Vector2[] Dirs =
        {
            new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, 1),
            new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1),
        };

        static readonly List<UIVertex> verts = new List<UIVertex>();

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive()) return;
            verts.Clear();
            vh.GetUIVertexStream(verts);
            int count = verts.Count;
            if (count == 0) return;
            var result = new List<UIVertex>(count * (Dirs.Length + 1));
            foreach (var d in Dirs)
            {
                for (int i = 0; i < count; i++)
                {
                    var v = verts[i];
                    v.position += (Vector3)(d * distance);
                    var c = color;
                    c.a *= v.color.a / 255f;
                    v.color = c;
                    result.Add(v);
                }
            }
            result.AddRange(verts);
            vh.Clear();
            vh.AddUIVertexTriangleStream(result);
        }
    }
}
