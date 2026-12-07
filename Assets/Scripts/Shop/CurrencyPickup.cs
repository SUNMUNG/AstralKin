using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 바닥에 떨어진 재화. 플레이어가 가까이 오면 끌려가고, 닿으면 RunCurrency에 더해진다.
    /// 네트워크 오브젝트가 아니다. 적이 죽으면 PC마다 자기 몫을 따로 만들고, 그 PC의 플레이어만 줍는다 (질답지 9-5 "각자 드랍").
    /// TEMP: 끌려오는 거리·속도는 기획서에 없어서 임시값.
    /// </summary>
    public class CurrencyPickup : MonoBehaviour
    {
        [SerializeField] float magnetRadius = 1.5f;
        [SerializeField] float magnetSpeed = 8f;
        [SerializeField] float collectRadius = 0.3f;
        [Tooltip("떨어진 뒤 끌려가기 시작할 때까지 (튀어나오는 느낌)")]
        [SerializeField] float pickupDelay = 0.3f;

        public int Amount { get; set; } = 1;

        float spawnTime;

        void Awake() => spawnTime = Time.time;

        void Update()
        {
            if (Time.time - spawnTime < pickupDelay) return;
            var player = PlayerMotor.Local;
            if (player == null) return;
            Vector2 target = (Vector2)player.transform.position + Vector2.up * 0.3f;
            Vector2 to = target - (Vector2)transform.position;
            float dist = to.magnitude;
            if (dist <= collectRadius)
            {
                // 별빛 나무 "반짝이 줍기": 확률로 1개 더 (NK 12/4)
                int extra = Random.value * 100f < AstralKin.Shared.RunModifiers.CoinFindPercent ? 1 : 0;
                RunCurrency.Add(Amount + extra);
                Destroy(gameObject);
                return;
            }
            if (dist <= magnetRadius)
                transform.position += (Vector3)(to / dist * Mathf.Min(dist, magnetSpeed * Time.deltaTime));
        }
    }
}
