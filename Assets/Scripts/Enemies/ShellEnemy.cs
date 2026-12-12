using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 방어 몹 (1층 ③ 별이끼 거북, TEMP: 아트 에셋 목록의 임시 컨셉): 느리게 다가와 근접 공격을 하고,
    /// 앞(쫓는 플레이어 쪽)에서 맞으면 피해가 크게 줄어든다. 옆이나 뒤를 때려야 한다.
    /// 앞을 막는 것은 방장이 판정한다. 앞쪽 표시(등껍질 방향)는 각 PC가 가장 가까운 플레이어 쪽으로 돌려서 보여 준다.
    /// </summary>
    public class ShellEnemy : MeleeEnemy
    {
        [Tooltip("앞쪽을 알려 주는 표시 (가장 가까운 플레이어 쪽으로 돈다). 없어도 됨")]
        [SerializeField] Transform frontMark;
        [Tooltip("이 각도(도) 안에서 맞으면 앞에서 맞은 것")]
        [SerializeField] float frontAngle = 60f;

        Vector2 facing = Vector2.down;

        protected override float ModifyIncomingDamage(float amount, Vector2 from)
        {
            amount = base.ModifyIncomingDamage(amount, from);
            Vector2 toHitter = from - (Vector2)transform.position;
            if (toHitter.sqrMagnitude < 0.0001f) return amount;
            float angle = Vector2.Angle(facing, toHitter);
            return angle <= frontAngle ? amount * config.frontDamageTaken : amount;
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead) return;
            var t = NearestPlayer();
            if (t != null)
            {
                Vector2 to = (Vector2)t.position - (Vector2)transform.position;
                if (to.sqrMagnitude > 0.01f) facing = Vector2.Lerp(facing, to.normalized, Time.deltaTime * 4f).normalized;
            }
            if (frontMark != null)
            {
                frontMark.localPosition = (Vector3)(facing * (config.bodyRadius + 0.1f)) + Vector3.up * 0.35f;
                frontMark.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg);
            }
        }
    }
}
