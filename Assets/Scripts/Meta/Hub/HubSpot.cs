using System;
using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Meta
{
    /// <summary>
    /// 마을에서 F로 쓰는 장소 (출발 포털, 해금, 상점, 게시판).
    /// 가까이 가면 화면 아래에 이름이 뜨고, F를 누르면 Used가 불린다. 연결된 기능이 없으면 안내 글만 띄운다.
    /// </summary>
    public class HubSpot : MonoBehaviour
    {
        public enum Kind { Portal, Unlock, Shop, Board }

        static readonly List<HubSpot> all = new List<HubSpot>();

        [SerializeField] Kind kind;
        [SerializeField] string title = "";
        [TextArea, SerializeField] string notReadyMessage = "";
        [Tooltip("이 거리(유닛) 안에 들어오면 쓸 수 있다")]
        [SerializeField] float radius = 1.5f;

        public Kind SpotKind => kind;
        public string Title => title;
        public string NotReadyMessage => notReadyMessage;

        /// <summary>F로 썼을 때. 기능을 붙일 쪽(런 시작, 해금 화면, 상점)이 듣는다. 듣는 쪽이 없으면 안내 글을 띄운다.</summary>
        public static event Action<HubSpot> Used;

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public void Setup(Kind kind, string title, string notReadyMessage, float radius)
        {
            this.kind = kind;
            this.title = title;
            this.notReadyMessage = notReadyMessage;
            this.radius = radius;
        }

        public static HubSpot Nearest(Vector2 position)
        {
            HubSpot best = null;
            float bestSq = float.MaxValue;
            foreach (var s in all)
            {
                float sq = ((Vector2)s.transform.position - position).sqrMagnitude;
                if (sq <= s.radius * s.radius && sq < bestSq) { best = s; bestSq = sq; }
            }
            return best;
        }

        public void Use(HubVillage village)
        {
            if (Used != null) Used(this);
            else if (!string.IsNullOrEmpty(notReadyMessage)) village.Say(notReadyMessage);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
