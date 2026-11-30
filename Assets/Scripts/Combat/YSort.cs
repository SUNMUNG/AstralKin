using UnityEngine;

namespace AstralKin.Combat
{
    /// <summary>화면 아래쪽(발 위치가 낮은) 오브젝트가 앞에 그려지게 정렬한다.</summary>
    public class YSort : MonoBehaviour
    {
        [SerializeField] SpriteRenderer target;
        [SerializeField] int offset;

        void Awake()
        {
            if (target == null) target = GetComponentInChildren<SpriteRenderer>();
        }

        void LateUpdate()
        {
            if (target != null) target.sortingOrder = Mathf.RoundToInt(-transform.position.y * 32f) + offset;
        }
    }
}
