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
        // Ascension: 출발 포털 옆 승천 오브젝트 (12/9 NK, HubAscensionAltar). Sage: 관측소 옆 현자에게 말 걸기 (12/12 NK 스토리, StoryDirector가 듣는다)
        public enum Kind { Portal, Unlock, Shop, Board, Ascension, Sage }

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

        /// <summary>그 종류의 장소 하나 (켜져 있는 것만, 없으면 null).</summary>
        public static HubSpot Find(Kind kind)
        {
            foreach (var s in all) if (s.kind == kind) return s;
            return null;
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
