using Unity.Netcode;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 돌진 몹 (1층 ⑤ 별뿔 사슴, 엘리트 큰 별뿔 사슴. TEMP: 아트 에셋 목록의 임시 컨셉):
    /// 거리가 가까워지면 멈춰서 예고(몸이 빛나고 늘어남)를 보인 뒤, 그 순간의 방향으로 곧게 돌진한다. 돌진 중에 닿으면 아프다.
    /// 벽에 막히거나 돌진 시간이 끝나면 멈추고, chargeCount만큼 연달아 돌진한 뒤 잠깐 쉰다 (엘리트는 2번).
    /// 멀티: 언제 어디로 돌진할지는 방장이 정한다. 위치는 NetworkTransform으로, 예고와 "닿으면 아픔"은 네트워크 변수로 보낸다.
    /// </summary>
    public class ChargerEnemy : Enemy
    {
        enum Mode : byte { Approach, Windup, Charge, Recover }

        readonly NetworkVariable<bool> netWindup = new NetworkVariable<bool>(false);

        Mode mode = Mode.Approach;
        float modeUntil;
        Vector2 chargeDir;
        int chargesLeft;
        float nextCharge;
        Vector2 lastPos;
        bool windupShown;
        float windupShownAt;
        Vector3 visualScale = Vector3.one;

        protected override void Awake()
        {
            base.Awake();
            if (visual != null) visualScale = visual.transform.localScale;
            nextCharge = Time.time + Random.Range(0.8f, 1.6f);
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer) return;
            netWindup.OnValueChanged += OnNetWindupChanged;
            ShowWindup(netWindup.Value);
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            netWindup.OnValueChanged -= OnNetWindupChanged;
        }

        void OnNetWindupChanged(bool previous, bool current) => ShowWindup(current);

        protected override void Think()
        {
            Vector2 dir = ToTarget(out float dist);
            switch (mode)
            {
                case Mode.Approach:
                    // 돌진 길이 벽에 막혀 있으면 돌진하지 않고 돌아서 다가간다 (NK 12/9).
                    bool clearLane = TargetInSight(config.bodyRadius * 0.8f);
                    if (dist <= config.chargeRange && Time.time >= nextCharge && clearLane)
                    {
                        chargesLeft = Mathf.Max(1, config.chargeCount);
                        BeginWindup();
                        return;
                    }
                    body.linearVelocity = dist > config.chargeRange * 0.6f || !clearLane ? ChaseDirection() * (config.moveSpeed * AstralKin.Shared.RunModifiers.EnemyMoveSpeedMultiplier) : Vector2.zero;
                    break;

                case Mode.Windup:
                    body.linearVelocity = Vector2.zero;
                    if (dir != Vector2.zero) chargeDir = dir;
                    if (Time.time >= modeUntil)
                    {
                        SetWindup(false);
                        mode = Mode.Charge;
                        modeUntil = Time.time + config.chargeTime;
                        lastPos = transform.position;
                        SetHarmful(true);
                    }
                    break;

                case Mode.Charge:
                    body.linearVelocity = chargeDir * config.chargeSpeed;
                    Vector2 pos = transform.position;
                    bool blocked = Time.time > modeUntil - config.chargeTime + 0.1f
                        && (pos - lastPos).magnitude < config.chargeSpeed * Time.fixedDeltaTime * 0.3f;
                    lastPos = pos;
                    if (Time.time >= modeUntil || blocked) EndCharge();
                    break;

                case Mode.Recover:
                    body.linearVelocity = Vector2.zero;
                    if (Time.time >= modeUntil)
                    {
                        if (chargesLeft > 0) BeginWindup(0.5f);
                        else
                        {
                            mode = Mode.Approach;
                            nextCharge = Time.time + config.attackCooldown;
                        }
                    }
                    break;
            }
        }

        void BeginWindup(float timeScale = 1f)
        {
            mode = Mode.Windup;
            modeUntil = Time.time + config.windup * timeScale;
            body.linearVelocity = Vector2.zero;
            SetWindup(true);
        }

        void EndCharge()
        {
            chargesLeft--;
            SetHarmful(false);
            body.linearVelocity = Vector2.zero;
            mode = Mode.Recover;
            modeUntil = Time.time + (chargesLeft > 0 ? 0.25f : config.chargeRecover);
        }

        protected override void OnInterrupted()
        {
            // 돌진 중에는 맞아도 멈추지 않는다. 예고 중에 맞으면 취소.
            if (mode != Mode.Windup) return;
            SetWindup(false);
            mode = Mode.Approach;
            nextCharge = Time.time + config.attackCooldown * 0.5f;
        }

        void SetWindup(bool on)
        {
            if (IsSpawned && IsServer) netWindup.Value = on;
            ShowWindup(on);
        }

        void ShowWindup(bool on)
        {
            windupShown = on;
            windupShownAt = Time.time;
        }

        protected override void Update()
        {
            base.Update();
            if (visual == null) return;
            // TEMP: 모션 대신 예고는 몸을 늘리고 밝게, 돌진은 앞으로 늘려서 보여 준다.
            if (windupShown && !IsDead)
            {
                float t = Mathf.Clamp01((Time.time - windupShownAt) / Mathf.Max(0.01f, config.windup));
                visual.transform.localScale = new Vector3(visualScale.x * (1f + 0.15f * t), visualScale.y * (1f - 0.1f * t), visualScale.z);
                SetTint(Color.Lerp(Color.white, new Color(1f, 0.95f, 0.6f, 1f), t));
            }
            else if (Harmful && !IsDead)
            {
                visual.transform.localScale = new Vector3(visualScale.x * 1.2f, visualScale.y * 0.9f, visualScale.z);
                SetTint(Color.white);
            }
            else if (visual.transform.localScale != visualScale)
            {
                visual.transform.localScale = visualScale;
                SetTint(Color.white);
            }
        }
    }
}
