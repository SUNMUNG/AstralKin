using System.Collections.Generic;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 대시(Space) 잔상 이펙트. 플레이어 루트(PlayerMotor가 있는 오브젝트)에 붙인다.
    /// - 대시하는 동안 일정 거리마다 지금 그려지는 대시 프레임을 복사해 그 자리에 남기고, DashGhost 셰이더로 별빛 잔상처럼 칠해 디더로 사라지게 한다.
    /// - 대시 시작 때 발밑에 별가루 터짐, 잔상 자리마다 작은 별 반짝이를 띄운다 (그림이 있을 때만).
    /// 내 플레이어는 PlayerMotor.Dashed, 다른 사람 플레이어는 애니메이터가 대시를 재생하는지로 알아챈다.
    /// PlayerMotor·애니메이터는 읽기만 한다 (NK 코드는 고치지 않음).
    /// </summary>
    [DisallowMultipleComponent]
    public class DashAfterimage : MonoBehaviour
    {
        /// <summary>옵션에서 끌 수 있게 열어 둔 값 (옵션 화면이 생기면 연결).</summary>
        public static bool Enabled = true;

        const string DefaultSetPath = "DashAfterimageSet";
        const float PixelsPerUnit = 32f;

        [SerializeField] DashAfterimageSet set;

        static readonly int FadeId = Shader.PropertyToID("_Fade");
        static readonly int HeatId = Shader.PropertyToID("_Heat");
        static Material ghostMaterial;

        PlayerMotor motor;
        DirectionalSpriteAnimator animator;
        SpriteRenderer body;
        Transform fxRoot;

        class Ghost
        {
            public SpriteRenderer sr;
            public float born;
            public int order;
        }

        readonly List<Ghost> ghosts = new List<Ghost>();
        readonly List<VfxFlipbook> flipbooks = new List<VfxFlipbook>();
        MaterialPropertyBlock block;

        bool dashing;
        float dashStart;
        float dashDuration;
        Vector3 lastGhostPos;
        Vector3 dashStartPos;
        int ghostsThisDash;

        public DashAfterimageSet Set
        {
            get => set;
            set => set = value;
        }

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            animator = GetComponentInChildren<DirectionalSpriteAnimator>();
            if (set == null) set = Resources.Load<DashAfterimageSet>(DefaultSetPath);
            block = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            if (motor != null) motor.Dashed += OnLocalDash;
        }

        void OnDisable()
        {
            if (motor != null) motor.Dashed -= OnLocalDash;
            dashing = false;
        }

        void OnDestroy()
        {
            if (fxRoot != null) Destroy(fxRoot.gameObject);
        }

        void OnLocalDash(Vector2 dir) => BeginDash();

        void BeginDash()
        {
            if (!Enabled || set == null) return;
            if (body == null) body = FindBody();
            if (body == null) return;
            EnsureRoot();

            dashing = true;
            dashStart = Time.time;
            dashDuration = motor != null && motor.Config != null ? Mathf.Max(0.05f, motor.Config.dashDuration) : 0.15f;
            dashStartPos = transform.position;
            lastGhostPos = body.transform.position;
            ghostsThisDash = 0;

            // 발밑 별가루: 바닥 효과라 몸보다 뒤에 그린다. 왼쪽으로 가면 좌우를 뒤집는다.
            if (set.burst != null && set.burst.Length > 0)
            {
                bool left = motor != null && motor.Animator != null && motor.Animator.LastFacing.x < -0.1f;
                Flipbook().Play(set.burst, set.burstFps, Snap(transform.position), body.sortingLayerID, body.sortingOrder - 2, left, Vector3.zero);
            }
        }

        void LateUpdate()
        {
            // 다른 사람 플레이어: 대시 동작이 새로 시작되면 대시로 본다.
            if (motor != null && motor.IsRemote && animator != null)
            {
                bool remoteDash = animator.Current == PlayerAction.Dash && !animator.Finished;
                if (remoteDash && !dashing) BeginDash();
                if (!remoteDash && dashing && Time.time - dashStart > dashDuration) dashing = false;
            }

            if (dashing) UpdateDash();
            UpdateGhosts();
        }

        void UpdateDash()
        {
            if (body == null || !Enabled)
            {
                dashing = false;
                return;
            }
            float elapsed = Time.time - dashStart;
            bool moving = motor == null || motor.IsRemote ? elapsed <= dashDuration + 0.05f : motor.IsDashing;
            if (!moving || ghostsThisDash >= set.maxGhostsPerDash)
            {
                if (motor == null || !motor.IsRemote) dashing = false;
                return;
            }
            if (elapsed < dashDuration * set.ghostStartAt) return;

            Vector3 pos = body.transform.position;
            if (ghostsThisDash > 0 && (pos - lastGhostPos).sqrMagnitude < set.ghostSpacing * set.ghostSpacing) return;
            lastGhostPos = pos;
            ghostsThisDash++;
            SpawnGhost(pos);
            TrySparkle(pos);
        }

        void SpawnGhost(Vector3 pos)
        {
            if (body.sprite == null) return;
            var mat = GhostMaterial(set.ghostShader);
            if (mat == null) return;

            Ghost g = null;
            foreach (var x in ghosts)
                if (!x.sr.enabled) { g = x; break; }
            if (g == null)
            {
                var go = new GameObject("DashGhost");
                go.transform.SetParent(fxRoot, false);
                g = new Ghost { sr = go.AddComponent<SpriteRenderer>() };
                g.sr.sharedMaterial = mat;
                ghosts.Add(g);
            }
            g.born = Time.time;
            g.sr.sprite = body.sprite;
            g.sr.flipX = body.flipX;
            g.sr.flipY = body.flipY;
            g.sr.sortingLayerID = body.sortingLayerID;
            // 잔상은 그 자리에 멈춰 있으니 생길 때의 Y 정렬 값을 쓰되, 주인 플레이어보다는 늘 뒤에 둔다 (UpdateGhosts).
            g.order = body.sortingOrder - 1;
            g.sr.sortingOrder = g.order;
            g.sr.transform.position = Snap(pos);
            g.sr.transform.localScale = body.transform.lossyScale;
            g.sr.enabled = true;
            ApplyGhost(g, 0f);
        }

        void UpdateGhosts()
        {
            foreach (var g in ghosts)
            {
                if (!g.sr.enabled) continue;
                float age = (Time.time - g.born) / Mathf.Max(0.01f, set.ghostLife);
                if (age >= 1f)
                {
                    g.sr.enabled = false;
                    continue;
                }
                // 위로 대시하면 플레이어의 Y 정렬 값이 잔상보다 작아져 잔상이 몸을 덮으므로, 몸보다 한 칸 뒤로 내린다.
                g.sr.sortingOrder = body != null ? Mathf.Min(g.order, body.sortingOrder - 1) : g.order;
                ApplyGhost(g, age);
            }
        }

        void ApplyGhost(Ghost g, float age)
        {
            g.sr.GetPropertyBlock(block);
            block.SetFloat(FadeId, 1f - age);
            block.SetFloat(HeatId, Mathf.Clamp01(1f - age * 1.4f));
            g.sr.SetPropertyBlock(block);
        }

        void TrySparkle(Vector3 bodyPos)
        {
            bool hasA = set.sparkleA != null && set.sparkleA.Length > 0;
            bool hasB = set.sparkleB != null && set.sparkleB.Length > 0;
            if (!hasA && !hasB) return;
            if (Random.value > set.sparkleChance) return;
            var frames = hasB && (!hasA || Random.value < set.sparkleBChance) ? set.sparkleB : set.sparkleA;
            var offset = new Vector3(Random.Range(-set.sparkleScatter.x, set.sparkleScatter.x), Random.Range(-set.sparkleScatter.y * 0.3f, set.sparkleScatter.y), 0f);
            Flipbook().Play(frames, set.sparkleFps, Snap(bodyPos + offset), body.sortingLayerID, body.sortingOrder + 1, Random.value < 0.5f, Vector3.up * set.sparkleRise);
        }

        VfxFlipbook Flipbook()
        {
            foreach (var f in flipbooks)
                if (!f.Playing) return f;
            var nf = VfxFlipbook.Create(fxRoot, "DashFx");
            flipbooks.Add(nf);
            return nf;
        }

        void EnsureRoot()
        {
            if (fxRoot != null) return;
            // 잔상은 월드에 남아야 하므로 플레이어 밑이 아니라 따로 둔다.
            fxRoot = new GameObject($"DashAfterimage ({name})").transform;
        }

        SpriteRenderer FindBody()
        {
            // 애니메이터가 그리는 몸 (PlayerVisibility가 만든 덧그림 레이어는 뺀다)
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true))
            {
                var m = sr.sharedMaterial;
                if (m != null && m.shader != null && m.shader.name.StartsWith("AstralKin/")) continue;
                return sr;
            }
            return null;
        }

        static Material GhostMaterial(Shader shader)
        {
            if (ghostMaterial != null) return ghostMaterial;
            if (shader == null) shader = Shader.Find("AstralKin/Vfx/DashGhost");
            if (shader == null)
            {
                Debug.LogWarning("[DashAfterimage] DashGhost 셰이더를 찾지 못했다.");
                return null;
            }
            ghostMaterial = new Material(shader) { name = "DashGhost", hideFlags = HideFlags.DontSave };
            return ghostMaterial;
        }

        static Vector3 Snap(Vector3 p)
        {
            return new Vector3(Mathf.Round(p.x * PixelsPerUnit) / PixelsPerUnit, Mathf.Round(p.y * PixelsPerUnit) / PixelsPerUnit, p.z);
        }
    }
}
