using UnityEngine;

namespace AstralKin.Player
{
    /// <summary>
    /// 동작 × 방향 프레임을 코드로 재생한다. 형태가 60개라 Animator 컨트롤러 대신 이 방식을 쓴다.
    /// </summary>
    public class DirectionalSpriteAnimator : MonoBehaviour
    {
        [SerializeField] CharacterAnimSet animSet;
        [SerializeField] SpriteRenderer target;

        PlayerAction current = PlayerAction.Idle;
        CharacterAnimSet.Clip clip;
        Dir5 dir = Dir5.S;
        bool flip;
        float time;
        float fps = 10f;
        bool loop = true;
        float pausedUntil; // TEMP(시험): 이 시각까지 그림을 넘기지 않는다 (내 캐릭터만 멈추는 히트스톱)

        public PlayerAction Current => current;
        public bool Finished { get; private set; }
        /// <summary>지금 보여 주는 장 번호 (0부터). 발이 닿는 장에 먼지를 내는 효과(GameFeel 5번)가 읽는다.</summary>
        public int FrameIndex { get; private set; }
        /// <summary>몸 그림.</summary>
        public SpriteRenderer Target => target;

        public CharacterAnimSet AnimSet
        {
            get => animSet;
            set { animSet = value; Play(current, LastFacing, true); }
        }

        public Vector2 LastFacing { get; private set; } = Vector2.down;

        void Awake()
        {
            if (target == null) target = GetComponentInChildren<SpriteRenderer>();
        }

        /// <summary>
        /// 동작을 재생한다. 같은 동작이 이미 재생 중이면 방향만 바꾼다 (restart=true면 처음부터).
        /// duration을 주면 그 시간에 한 번 끝나도록 속도를 맞춘다.
        /// </summary>
        public void Play(PlayerAction action, Vector2 facing, bool restart = false, float duration = 0f)
        {
            SetFacing(facing);
            if (!restart && action == current && clip != null) return;
            current = action;
            clip = animSet != null ? animSet.Find(action) : null;
            time = 0f;
            Finished = false;
            if (clip != null)
            {
                loop = clip.loop;
                int count = Mathf.Max(1, clip.Get(dir).Length);
                fps = duration > 0f ? count / duration : clip.fps;
            }
            Apply();
        }

        /// <summary>TEMP(시험): seconds 동안 지금 장에서 멈춘다 (내 캐릭터만 멈추는 히트스톱, PlayerMotor.HitPause_TEMP가 부른다).</summary>
        public void Pause(float seconds)
        {
            pausedUntil = Mathf.Max(pausedUntil, Time.time) + Mathf.Max(0f, seconds);
        }

        /// <summary>TEMP(시험): 멈춤을 바로 푼다 (멈춘 동안 새 동작이 시작되면 PlayerMotor가 부른다).</summary>
        public void Resume_TEMP() => pausedUntil = 0f;

        public void SetFacing(Vector2 facing)
        {
            if (facing.sqrMagnitude > 0.0001f) LastFacing = facing.normalized;
            dir = Facing.ToDir5(LastFacing, out flip);
        }

        void Update()
        {
            if (Time.time < pausedUntil) return;
            time += Time.deltaTime;
            Apply();
        }

        void Apply()
        {
            if (target == null) return;
            target.flipX = flip;
            if (clip == null)
            {
                if (animSet != null) target.sprite = animSet.Rotation(dir);
                return;
            }
            var frames = clip.Get(dir);
            if (frames == null || frames.Length == 0) frames = clip.s;
            if (frames == null || frames.Length == 0) return;
            int i = Mathf.FloorToInt(time * fps);
            if (loop) i %= frames.Length;
            else if (i >= frames.Length)
            {
                i = frames.Length - 1;
                Finished = true;
            }
            FrameIndex = i;
            target.sprite = frames[i];
        }
    }
}
