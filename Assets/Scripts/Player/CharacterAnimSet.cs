using System;
using System.Collections.Generic;
using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>캐릭터 형태 하나가 쓰는 동작 목록.</summary>
    public enum PlayerAction
    {
        Idle,
        Run,
        Dash,
        Attack,
        Heavy,
        SkillQ,
        SkillE,
        Ult,
        Hurt,
        Down
    }

    /// <summary>
    /// 캐릭터 형태 하나의 그림 묶음. 동작마다 5방향(S, SE, E, NE, N) 프레임을 담는다.
    /// 없는 동작은 fallback 동작으로, 그것도 없으면 정지 그림(rotations)으로 대신한다.
    /// </summary>
    [CreateAssetMenu(menuName = "AstralKin/Character Anim Set", fileName = "AnimSet")]
    public class CharacterAnimSet : ScriptableObject
    {
        [Serializable]
        public class Clip
        {
            public PlayerAction action;
            [Tooltip("초당 프레임. 동작 길이를 코드에서 정하면 그 길이에 맞춰 늘어난다.")]
            public float fps = 10f;
            public bool loop;
            public Sprite[] s = new Sprite[0];
            public Sprite[] se = new Sprite[0];
            public Sprite[] e = new Sprite[0];
            public Sprite[] ne = new Sprite[0];
            public Sprite[] n = new Sprite[0];

            public Sprite[] Get(Dir5 d)
            {
                switch (d)
                {
                    case Dir5.S: return s;
                    case Dir5.SE: return se;
                    case Dir5.E: return e;
                    case Dir5.NE: return ne;
                    default: return n;
                }
            }
        }

        [Tooltip("정지 그림 5방향: S, SE, E, NE, N")]
        public Sprite[] rotations = new Sprite[5];

        public List<Clip> clips = new List<Clip>();

        /// <summary>그림이 없을 때 대신 쓸 동작.</summary>
        static PlayerAction Fallback(PlayerAction a)
        {
            switch (a)
            {
                case PlayerAction.Heavy:
                case PlayerAction.Ult: return PlayerAction.Attack;
                case PlayerAction.SkillQ: return PlayerAction.Attack;
                case PlayerAction.SkillE: return PlayerAction.Dash;
                case PlayerAction.Dash: return PlayerAction.Run;
                case PlayerAction.Hurt:
                case PlayerAction.Down: return PlayerAction.Idle;
                default: return PlayerAction.Idle;
            }
        }

        public Clip Find(PlayerAction a)
        {
            for (int guard = 0; guard < 4; guard++)
            {
                foreach (var c in clips)
                    if (c.action == a && c.s != null && c.s.Length > 0) return c;
                if (a == PlayerAction.Idle) break;
                a = Fallback(a);
            }
            return null;
        }

        public Sprite Rotation(Dir5 d)
        {
            int i = (int)d;
            return rotations != null && i < rotations.Length ? rotations[i] : null;
        }
    }
}
