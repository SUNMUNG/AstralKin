using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>그림이 있는 5방향. 서쪽 3방향은 동쪽 그림을 좌우 반전해서 쓴다.</summary>
    public enum Dir5
    {
        S,
        SE,
        E,
        NE,
        N
    }

    public static class Facing
    {
        /// <summary>방향 벡터를 그림 방향(5방향)과 좌우 반전 여부로 바꾼다.</summary>
        public static Dir5 ToDir5(Vector2 v, out bool flipX)
        {
            flipX = false;
            if (v.sqrMagnitude < 0.0001f) return Dir5.S;
            float angle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg; // 동쪽 0도, 반시계
            int sector = Mathf.RoundToInt(angle / 45f); // -4..4
            switch (sector)
            {
                case 0: return Dir5.E;
                case 1: return Dir5.NE;
                case 2: return Dir5.N;
                case 3: flipX = true; return Dir5.NE;
                case 4:
                case -4: flipX = true; return Dir5.E;
                case -3: flipX = true; return Dir5.SE;
                case -2: return Dir5.S;
                default: return Dir5.SE; // -1
            }
        }
    }
}
