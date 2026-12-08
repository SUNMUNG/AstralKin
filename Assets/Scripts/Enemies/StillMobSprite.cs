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
                float x = Mathf.Abs(delta.x) > 0.0005f ? delta.x : enemy.DirectionToNearestPlayer().x;
                if (x < -0.05f) flip = true;
                else if (x > 0.05f) flip = false;
            }
            if (target.sprite != sprite) target.sprite = sprite; // 다른 코드가 그림을 바꿔도 다시 맞춘다
            target.flipX = flip;
        }
    }
}
