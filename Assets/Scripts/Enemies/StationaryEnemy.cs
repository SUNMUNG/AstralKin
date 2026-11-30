using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 움직이지도 공격하지도 않는 적 (보스 기믹의 빛 열매 등). 부숴야 하는 대상.
    /// TEMP: 모양은 단색 도형, 숨 쉬듯 크기가 조금 변한다.
    /// </summary>
    public class StationaryEnemy : Enemy
    {
        Vector3 visualScale = Vector3.one;

        protected override void Awake()
        {
            base.Awake();
            body.bodyType = RigidbodyType2D.Kinematic; // 밀리지 않는다
            if (visual != null) visualScale = visual.transform.localScale;
        }

        protected override void Think() => body.linearVelocity = Vector2.zero;

        protected override void Update()
        {
            base.Update();
            if (visual != null && !IsDead) visual.transform.localScale = visualScale * (1f + 0.06f * Mathf.Sin(Time.time * 4f));
        }
    }
}
