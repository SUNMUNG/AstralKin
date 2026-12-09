using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Shop
{
    /// <summary>
    /// 바닥에 떨어진 재화. 플레이어가 가까이 오면 끌려가고, 닿으면 RunCurrency에 더해진다.
    /// 몹이 떨어뜨린 재화(AutoCollect)는 플레이어가 어디에 있든 잠깐 튀어나온 뒤 저절로 날아가 먹힌다 (NK 12/9).
    /// 네트워크 오브젝트가 아니다. 적이 죽으면 PC마다 자기 몫을 따로 만들고, 그 PC의 플레이어만 줍는다 (질답지 9-5 "각자 드랍").
    /// 그래서 자동 획득도 각자 자기 캐릭터에게 날아가고, 멀리 있는 사람도 자기 몫을 다 받는다.
    /// TEMP: 끌려오는 거리·속도·가속은 기획서에 없어서 임시값.
    /// </summary>
    public class CurrencyPickup : MonoBehaviour
    {
        [SerializeField] float magnetRadius = 1.5f;
        [SerializeField] float magnetSpeed = 8f;
        [SerializeField] float collectRadius = 0.3f;
        [Tooltip("떨어진 뒤 끌려가기 시작할 때까지 (튀어나오는 느낌)")]
        [SerializeField] float pickupDelay = 0.3f;

        [Header("자동 획득 (몹 드롭)")]
        [Tooltip("자동 획득이 날아가기 시작할 때의 속도 (칸/초). TEMP")]
        [SerializeField] float autoStartSpeed = 6f;
        [Tooltip("자동 획득이 날아가는 동안 붙는 가속 (칸/초²). 멀리 있어도 금방 닿게 한다. TEMP")]
        [SerializeField] float autoAcceleration = 40f;
        [Tooltip("자동 획득이 이 시간(초) 안에 닿지 못하면 바로 더한다 (방을 옮기는 중 등). TEMP")]
        [SerializeField] float autoMaxFlightTime = 2f;

        public int Amount { get; set; } = 1;

        /// <summary>true면 거리와 상관없이 이 PC의 플레이어에게 날아가 먹힌다 (몹이 떨어뜨린 재화).</summary>
        public bool AutoCollect { get; set; }

        float spawnTime;
        float autoSpeed;
        bool collected;

        /// <summary>이 PC에 있는 재화 전부.</summary>
        static readonly System.Collections.Generic.List<CurrencyPickup> All = new System.Collections.Generic.List<CurrencyPickup>();

        void Awake() => spawnTime = Time.time;
        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>
        /// 바닥에 남거나 날아오던 재화를 모두 없앤다 (판이 끝나 마을로 돌아올 때, 12/9 NK).
        /// 안 치우면 날아오던 재화가 판 재화를 비운 뒤에 더해지고, 던전 자리에 남은 재화는 다음 판 같은 자리에서 주워졌다.
        /// </summary>
        public static void ClearAll()
        {
            foreach (var pickup in All.ToArray())
                if (pickup != null)
                {
                    pickup.collected = true;
                    Destroy(pickup.gameObject);
                }
            All.Clear();
        }

        void Update()
        {
            if (collected) return;
            float age = Time.time - spawnTime;
            if (age < pickupDelay) return;
            var player = PlayerMotor.Local;
            if (player == null) return;
            Vector2 target = (Vector2)player.transform.position + Vector2.up * 0.3f;
            Vector2 to = target - (Vector2)transform.position;
            float dist = to.magnitude;
            if (dist <= collectRadius || (AutoCollect && age - pickupDelay >= autoMaxFlightTime))
            {
                Collect();
                return;
            }
            if (AutoCollect)
            {
                if (autoSpeed <= 0f) autoSpeed = autoStartSpeed;
                autoSpeed += autoAcceleration * Time.deltaTime;
                transform.position += (Vector3)(to / dist * Mathf.Min(dist, autoSpeed * Time.deltaTime));
                return;
            }
            if (dist <= magnetRadius)
                transform.position += (Vector3)(to / dist * Mathf.Min(dist, magnetSpeed * Time.deltaTime));
        }

        void Collect()
        {
            collected = true;
            // 별빛 나무 "반짝이 줍기": 확률로 1개 더 (NK 12/4)
            int extra = Random.value * 100f < AstralKin.Shared.RunModifiers.CoinFindPercent ? 1 : 0;
            RunCurrency.Add(Amount + extra);
            Destroy(gameObject);
        }
    }
}
