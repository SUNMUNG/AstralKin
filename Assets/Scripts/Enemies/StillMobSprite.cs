using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 몹 그림 한 장을 그대로 보여 준다 (애니메이션 없음). 움직이는 쪽이나 가까운 플레이어 쪽으로 좌우만 뒤집는다.
    /// </summary>
    public class StillMobSprite : MonoBehaviour
    {
        Enemy enemy;
        SpriteRenderer target;
        Sprite sprite;
        Vector2 lastPos;
        bool flip;

        public void Setup(Enemy enemy, SpriteRenderer target, Sprite sprite)
        {
            this.enemy = enemy;
            this.target = target;
            this.sprite = sprite;
            lastPos = transform.position;
            target.sprite = sprite;
            target.flipX = false;
        }

        void LateUpdate()
        {
            if (enemy == null || target == null) return;
            Vector2 pos = transform.position;
            Vector2 delta = pos - lastPos;
            lastPos = pos;
            if (!enemy.IsDead)
            {
                // 한 프레임 이동량이 아니라 초당 속도로 본다 (한 프레임에 0.02~0.05칸이라 아래 0.05 기준을 못 넘어 이동 중에 안 뒤집히던 문제)
                float vx = delta.x / Mathf.Max(0.0001f, Time.deltaTime);
                float x = Mathf.Abs(vx) > 0.3f ? vx : enemy.DirectionToNearestPlayer().x;
                if (x < -0.05f) flip = true;
                else if (x > 0.05f) flip = false;
            }
            if (target.sprite != sprite) target.sprite = sprite; // 다른 코드가 그림을 바꿔도 다시 맞춘다
            target.flipX = flip;
        }
    }
}
