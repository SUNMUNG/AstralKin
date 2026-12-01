using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 이 스프라이트 뒤로 들어간 플레이어를 실루엣으로 보이게 한다 (플레이어가 잘 보이게 하는 방법 5번).
    /// 캐릭터를 가릴 수 있는 큰 그림(벽 윗면, 큰 소품, 보스)에 붙인다. 붙이는 곳은 SH 쪽 프리팹이다.
    /// 같은 그림을 색 없이 한 번 더 그려서 "플레이어가 가려졌다"는 표시(스텐실)만 남긴다. 화면에 보이는 그림은 바뀌지 않는다.
    /// 지금은 SpriteRenderer만 된다 (타일맵은 아직 안 된다). 정렬은 원래 그림의 정렬 값을 그대로 따라간다.
    /// </summary>
    [DefaultExecutionOrder(10000)] // YSort가 정렬 값을 정한 뒤에 따라 한다
    public class SilhouetteOccluder : MonoBehaviour
    {
        [Tooltip("가리는 그림. 비워 두면 이 오브젝트나 자식의 첫 SpriteRenderer를 쓴다.")]
        [SerializeField] SpriteRenderer target;

        SpriteRenderer writer;

        void Start()
        {
            if (target == null) target = GetComponentInChildren<SpriteRenderer>();
            var material = PlayerVisibility.OccluderMaterial;
            if (target == null || material == null) return;

            var go = new GameObject("_실루엣 가림 표시 (스텐실)");
            go.transform.SetParent(target.transform, false);
            writer = go.AddComponent<SpriteRenderer>();
            writer.sharedMaterial = material;
            LateUpdate();
        }

        void LateUpdate()
        {
            if (writer == null || target == null) return;
            bool on = target.enabled && target.gameObject.activeInHierarchy && target.sprite != null;
            if (writer.enabled != on) writer.enabled = on;
            if (!on) return;
            writer.sprite = target.sprite;
            writer.flipX = target.flipX;
            writer.flipY = target.flipY;
            writer.sortingLayerID = target.sortingLayerID;
            writer.sortingOrder = target.sortingOrder;
        }

        void OnDestroy()
        {
            if (writer != null) Destroy(writer.gameObject);
        }
    }
}
