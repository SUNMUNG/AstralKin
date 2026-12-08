using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Rooms
{
    /// <summary>
    /// 분위기 조명의 빛 하나 (SH 12/8). 빛나는 소품(등불, 수정, 용암 바위) 자리에 RoomDressing이 붙인다.
    /// 그림은 없고 자리·색·반지름만 가진다. 켜져 있는 빛을 MoodLighting이 모아서 MoodLit 셰이더에 넘긴다.
    /// 그림일 뿐이라 네트워크로 맞추지 않는다 (자리는 방 번호로 정해져 모든 PC에서 같다).
    /// </summary>
    public class MoodLight : MonoBehaviour
    {
        internal static readonly List<MoodLight> Active = new List<MoodLight>();

        [Tooltip("빛 색 × 세기 (sRGB 배수. 1이면 원래 밝기만큼 더한다)")]
        public Vector3 color = Vector3.one;
        [Tooltip("빛이 닿는 반지름 (유닛)")]
        public float radius = 4f;
        [Tooltip("바닥에서 빛까지 높이 (유닛). 낮을수록 요철이 뚜렷하다")]
        public float height = 1.06f;
        [Tooltip("그림 밝기로 잰 요철을 반영할지. 끄면 둥글게 고르게 밝힌다")]
        public bool bump = true;

        /// <summary>빛마다 다른 숨쉬기 박자 (자리로 정한다).</summary>
        internal float Phase { get; private set; }

        void OnEnable()
        {
            Vector3 p = transform.position;
            Phase = (p.x * 12.9898f + p.y * 78.233f) % 6.2832f;
            Active.Add(this);
        }

        void OnDisable() => Active.Remove(this);
    }
}
