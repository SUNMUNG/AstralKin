using System;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Enemies
{
    /// <summary>
    /// 몹 모션을 동작 × 5방향 프레임으로 재생한다 (서쪽 3방향은 동쪽 그림을 뒤집어 쓴다).
    /// 어떤 동작을 보여 줄지는 적의 상태를 보고 PC마다 스스로 정한다. 그래서 네트워크로 따로 보내는 것이 없다.
    /// - 죽음 > 공격 > 예고 > 피격 > 이동 > 대기 순서로 고른다.
    /// - 이동은 위치가 바뀌는 것을 보고 정한다 (참가자 PC에서는 물리 속도가 0이라서).
    /// 동작의 그림이 비어 있으면 대기 그림을 쓴다.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemySpriteAnimator : MonoBehaviour
    {
        public enum Action : byte { Idle, Move, Telegraph, Attack, Hurt, Death }

        [Serializable]
        public class Clip
        {
            public Action action;
            public float fps = 10f;
            public bool loop = true;
            public Sprite[] s;
            public Sprite[] se;
            public Sprite[] e;
            public Sprite[] ne;
            public Sprite[] n;

            public Sprite[] Get(Dir5 d)
            {
                Sprite[] f = d switch { Dir5.S => s, Dir5.SE => se, Dir5.E => e, Dir5.NE => ne, _ => n };
                return f != null && f.Length > 0 ? f : s;
            }

            public float Length => Mathf.Max(1, s != null ? s.Length : 1) / Mathf.Max(0.01f, fps);
        }

        [SerializeField] Enemy enemy;
        [SerializeField] SpriteRenderer target;
        [SerializeField] Clip[] clips = Array.Empty<Clip>();
        [Tooltip("맞은 뒤 피격 모션을 보여 주는 시간 (초)")]
        [SerializeField] float hurtTime = 0.3f;
        [Tooltip("이 속도(유닛/초)보다 빠르게 움직이면 이동 모션")]
        [SerializeField] float moveThreshold = 0.15f;

        MeleeEnemy melee;
        Action current = (Action)255;
        Clip clip;
        float time;
        Dir5 dir = Dir5.S;
        bool flip;
        Vector2 lastPos;
        float speed;

        void Awake()
        {
            if (enemy == null) enemy = GetComponent<Enemy>();
            if (target == null) target = GetComponentInChildren<SpriteRenderer>();
            melee = enemy as MeleeEnemy;
            lastPos = transform.position;
        }

        void Update()
        {
            if (enemy == null || target == null) return;
            Vector2 pos = transform.position;
            Vector2 delta = pos - lastPos;
            lastPos = pos;
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            speed = Mathf.Lerp(speed, delta.magnitude / dt, 0.5f);

            var next = Choose();
            Vector2 face = next == Action.Move && delta.sqrMagnitude > 0.000001f ? delta : enemy.DirectionToNearestPlayer();
            if (next != Action.Death && face.sqrMagnitude > 0.0001f) dir = Facing.ToDir5(face, out flip);

            if (next != current)
            {
                current = next;
                clip = Find(next) ?? Find(Action.Idle);
                time = 0f;
            }
            else time += Time.deltaTime;
            Apply();
        }

        Action Choose()
        {
            if (enemy.IsDead) return Action.Death;
            if (melee != null)
            {
                var attack = Find(Action.Attack);
                if (attack != null && Time.time - melee.LastStrikeTime < attack.Length) return Action.Attack;
                if (melee.IsWindingUp) return Action.Telegraph;
            }
            if (Time.time - enemy.LastHurtTime < hurtTime) return Action.Hurt;
            return speed > moveThreshold ? Action.Move : Action.Idle;
        }

        Clip Find(Action a)
        {
            foreach (var c in clips)
                if (c != null && c.action == a && c.s != null && c.s.Length > 0) return c;
            return null;
        }

        void Apply()
        {
            if (clip == null) return;
            var frames = clip.Get(dir);
            if (frames == null || frames.Length == 0) return;
            int i = Mathf.FloorToInt(time * clip.fps);
            i = clip.loop ? i % frames.Length : Mathf.Min(i, frames.Length - 1);
            target.sprite = frames[i];
            target.flipX = flip;
        }
    }
}
