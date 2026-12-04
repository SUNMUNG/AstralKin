using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP (NK 12/4): 임시 무료 에셋을 플레이어 쪽에 입힌다. 출처와 라이선스는 같은 폴더의 CREDITS_TEMP.md.
    /// - 별의 아이 모션: 모든 플레이어의 그림을 무료 전사(Tiny Questers Free Warrior)로 바꾼다. 형태가 바뀌어도 다시 입힌다.
    ///   그림 크기는 원래 그림 크기(PPU 32, 1배)로 그리고, 발 위치는 별의 아이와 같게(기준점 아래 0.75유닛) 맞췄다.
    /// - 전투 이펙트: 공격·스킬·대시·피격·진화·몹 피격·몹 처치·아이템 효과 때 무료 이펙트 애니메이션을 원래 임시 도형 위에 겹쳐 띄운다.
    /// 그림은 Resources/NKFree_TEMP에 있다. 그림이 없으면 아무 일도 하지 않는다.
    /// 실제 게임 프리팹과 NK 본 코드는 고치지 않았다. 최종 그림(SH)이 나오면 이 폴더째 지운다.
    /// 소리와 1~5맵 몹은 SH의 FreeAssets_TEMP가 Resources/Free_TEMP/skins_TEMP.txt를 읽어 입힌다 (이 폴더에 같이 있다).
    /// 던전 타일, 마을 땅·장식·NPC, 상점 주인은 NKWorldSkin_TEMP가 입힌다.
    /// </summary>
    public class NKFreeAssets_TEMP : MonoBehaviour
    {
        const string Root = "NKFree_TEMP/";
        /// <summary>전사 그림 1픽셀 = 1/32유닛 (원래 그림 크기, 게임 기준 PPU와 같다). 2배로 키웠더니 너무 커 보여서 1배로 되돌렸다.</summary>
        const float WarriorPpu = 32f;
        /// <summary>별의 아이 그림의 발은 기준점보다 0.75유닛 아래에 있다. 전사도 같게 맞춘다.</summary>
        const float FeetBelowPivot = 0.75f;
        /// <summary>이펙트 그림 1픽셀 = 1/32유닛 (게임과 같은 크기).</summary>
        const float FxPpu = 32f;

        static NKFreeAssets_TEMP instance;

        CharacterAnimSet warriorSet;
        readonly Dictionary<string, Sprite[]> fxCache = new Dictionary<string, Sprite[]>();
        readonly HashSet<Enemy> seenEnemies = new HashSet<Enemy>();
        readonly Dictionary<Enemy, float> lastSpark = new Dictionary<Enemy, float>();
        readonly List<Enemy> scratch = new List<Enemy>();
        readonly HashSet<PlayerMotor> hookedPlayers = new HashSet<PlayerMotor>();
        int sortingLayer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            if (Resources.Load<Texture2D>(Root + "warrior_idle_down_TEMP") == null) return; // 임시 에셋을 넣지 않았으면 켜지 않는다
            var go = new GameObject("NKFreeAssets_TEMP");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<NKFreeAssets_TEMP>();
        }

        void Awake()
        {
            warriorSet = BuildWarriorSet();
            Debug.Log($"[NKFreeAssets_TEMP] 전사 그림 {(warriorSet != null ? "준비됨" : "없음")}");
        }

        void LateUpdate()
        {
            foreach (var motor in FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None))
            {
                if (motor == null) continue;
                SkinPlayer(motor);
                HookPlayer(motor);
            }
            WatchEnemies();
        }

        // ---- 별의 아이 모션 → 무료 전사 ----

        void SkinPlayer(PlayerMotor motor)
        {
            if (warriorSet == null) return;
            var animator = motor.GetComponentInChildren<DirectionalSpriteAnimator>();
            if (animator == null) return;
            // 형태가 바뀌면(진화) PlayerForm이 그 형태의 그림을 넣는다. 그때마다 다시 전사로 바꾼다
            if (animator.AnimSet != warriorSet) animator.AnimSet = warriorSet;
        }

        CharacterAnimSet BuildWarriorSet()
        {
            var idleDown = Strip("warrior_idle_down_TEMP", 64, 49, 32, 11);
            var idleUp = Strip("warrior_idle_up_TEMP", 64, 49, 32, 11);
            var walkDown = Strip("warrior_walk_down_TEMP", 64, 49, 32, 11);
            var walkUp = Strip("warrior_walk_up_TEMP", 64, 49, 32, 11);
            var walkRight = Strip("warrior_walk_right_TEMP", 64, 49, 32, 11);
            if (idleDown == null || idleUp == null || walkRight == null) return null;
            // 공격은 128칸, 한 줄에 16칸씩 2줄. 아래·위 20프레임, 옆 18프레임
            var atkDown = Strip("warrior_attack_down_stay_TEMP", 128, 128, 64, 50, 20);
            var atkUp = Strip("warrior_attack_up_stay_TEMP", 128, 128, 64, 50, 20);
            var atkRight = Strip("warrior_attack_right_stay_TEMP", 128, 128, 64, 50, 18);
            var hit = Strip("warrior_hit_TEMP", 64, 49, 32, 11);
            var die = Strip("warrior_die_TEMP", 73, 49, 32, 11);
            var win = Strip("warrior_win_right_TEMP", 64, 64, 32, 11);

            var set = ScriptableObject.CreateInstance<CharacterAnimSet>();
            set.name = "Warrior_AnimSet_TEMP";
            // 방향: S, SE, E, NE, N (서쪽은 동쪽을 뒤집는다). 대각선은 옆모습을 쓴다
            set.rotations = new[] { idleDown[0], walkRight[0], walkRight[0], walkRight[0], idleUp[0] };
            var side = new[] { walkRight[0] };
            set.clips = new List<CharacterAnimSet.Clip>
            {
                Clip(PlayerAction.Idle, 6f, true, idleDown, side, side, side, idleUp),
                Clip(PlayerAction.Run, 9f, true, walkDown, walkRight, walkRight, walkRight, walkUp),
                Clip(PlayerAction.Attack, 24f, false, atkDown, atkRight, atkRight, atkRight, atkUp),
                Clip(PlayerAction.Heavy, 20f, false, atkDown, atkRight, atkRight, atkRight, atkUp),
                Clip(PlayerAction.SkillQ, 24f, false, atkDown, atkRight, atkRight, atkRight, atkUp),
                Clip(PlayerAction.Ult, 20f, false, atkDown, atkRight, atkRight, atkRight, atkUp),
                Clip(PlayerAction.SkillE, 14f, false, win, win, win, win, win),
                Clip(PlayerAction.Hurt, 8f, false, hit, hit, hit, hit, hit),
                Clip(PlayerAction.Down, 10f, false, die, die, die, die, die),
            };
            return set;
        }

        static CharacterAnimSet.Clip Clip(PlayerAction action, float fps, bool loop, Sprite[] s, Sprite[] se, Sprite[] e, Sprite[] ne, Sprite[] n) =>
            new CharacterAnimSet.Clip { action = action, fps = fps, loop = loop, s = s ?? new Sprite[0], se = se ?? new Sprite[0], e = e ?? new Sprite[0], ne = ne ?? new Sprite[0], n = n ?? new Sprite[0] };

        /// <summary>
        /// 위 왼쪽부터 오른쪽으로, 줄이 끝나면 아래 줄로 칸을 자른다. 기준점은 (pivotX, 발 높이 + 0.75유닛)이다 (발 높이는 칸 아래에서 센 픽셀).
        /// </summary>
        static Sprite[] Strip(string name, int cellW, int cellH, int pivotX, int feetY, int maxFrames = 0)
        {
            var tex = Resources.Load<Texture2D>(Root + name);
            if (tex == null)
            {
                Debug.LogWarning($"[NKFreeAssets_TEMP] 그림이 없다: {name}");
                return null;
            }
            tex.filterMode = FilterMode.Point;
            int cols = tex.width / cellW, rows = tex.height / cellH;
            var pivot = new Vector2((float)pivotX / cellW, (feetY + FeetBelowPivot * WarriorPpu) / cellH);
            var list = new List<Sprite>();
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    if (maxFrames > 0 && list.Count >= maxFrames) break;
                    var rect = new Rect(c * cellW, tex.height - (r + 1) * cellH, cellW, cellH);
                    var sprite = Sprite.Create(tex, rect, pivot, WarriorPpu, 0, SpriteMeshType.FullRect);
                    sprite.name = $"{name}_{list.Count}";
                    list.Add(sprite);
                }
            return list.ToArray();
        }

        // ---- 이펙트 ----

        void HookPlayer(PlayerMotor motor)
        {
            if (!hookedPlayers.Add(motor)) return;
            var sr = motor.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sortingLayer = sr.sortingLayerID;
            motor.ActionPlayed += (action, dir, duration) => OnAction(motor, action, dir);
            motor.Dashed += dir => Fx("fx_na_smoke_TEMP", Feet(motor), 0f, FxPpu, 16f);
            var health = motor.GetComponent<PlayerHealth>();
            if (health != null)
            {
                health.Hurt += amount => Fx("fx_hit_spark_fire_24_TEMP", Body(motor), 0f, FxPpu, 20f);
                health.Revived += () => Fx("fx_magic_holy_32_TEMP", Body(motor), 0f, FxPpu, 14f);
            }
            var form = motor.GetComponent<PlayerForm>();
            if (form != null)
                form.FormChanged += (previous, current) =>
                {
                    if (previous != null && current != null && current.tier > previous.tier) Fx("fx_foozle_portal_TEMP", Body(motor), 0f, FxPpu, 12f);
                };
            var combat = motor.GetComponent<PlayerCombat>();
            if (combat != null) combat.CastStarted += (kind, position, aim, scale, seed) => OnCast(kind.ToString(), position);
        }

        void OnAction(PlayerMotor motor, PlayerAction action, Vector2 dir)
        {
            if (motor == null) return;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.down;
            dir.Normalize();
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            switch (action)
            {
                // 칼질: 32px 그림을 2배로 (기본 공격 범위 1.6유닛쯤에 맞춘다)
                case PlayerAction.Attack: Fx("fx_na_slash_curved_TEMP", Body(motor) + dir * 0.9f, angle, 16f, 18f); break;
                case PlayerAction.Heavy: Fx("fx_na_slash_double_TEMP", Body(motor) + dir * 1.1f, angle, 12f, 14f); break;
                case PlayerAction.SkillQ: Fx("fx_magic_arcane_32_TEMP", Body(motor) + dir * 0.8f, 0f, FxPpu, 18f); break;
                case PlayerAction.SkillE: Fx("fx_magic_holy_48_TEMP", Body(motor), 0f, FxPpu, 16f); break;
                case PlayerAction.Ult: Fx("fx_magic_arcane_64_TEMP", Body(motor), 0f, FxPpu, 14f); break;
            }
        }

        /// <summary>아이템 효과 (내 PC에서 쓴 것). 종류 이름으로 고른다 (번호가 바뀌어도 깨지지 않게).</summary>
        void OnCast(string kind, Vector2 position)
        {
            switch (kind)
            {
                case "ItemMeteor": Fx("fx_explosion_fire_64_a_TEMP", position, 0f, FxPpu, 16f); break;
                case "StarBurst": Fx("fx_magic_holy_32_TEMP", position, 0f, FxPpu, 16f); break;
                case "Area": Fx("fx_magic_poison_48_TEMP", position, 0f, FxPpu, 12f); break;
                case "ItemRing": Fx("fx_magic_ice_48_TEMP", position, 0f, FxPpu, 14f); break;
                case "Burst": Fx("fx_explosion_gold_48_TEMP", position, 0f, FxPpu, 16f); break;
            }
        }

        void WatchEnemies()
        {
            if (Enemy.Alive.Count == 0)
            {
                if (seenEnemies.Count > 0) { seenEnemies.Clear(); lastSpark.Clear(); }
                return;
            }
            scratch.Clear();
            scratch.AddRange(Enemy.Alive);
            foreach (var e in scratch)
            {
                if (e == null || !seenEnemies.Add(e)) continue;
                e.Damaged += OnEnemyDamaged;
                e.Died += OnEnemyDied;
            }
        }

        void OnEnemyDamaged(Enemy enemy)
        {
            if (enemy == null) return;
            if (lastSpark.TryGetValue(enemy, out float at) && Time.time - at < 0.08f) return;
            lastSpark[enemy] = Time.time;
            Fx(Random.value < 0.5f ? "fx_hit_spark_arcane_32_TEMP" : "fx_hit_spark_white_32_TEMP", enemy.HitPoint, Random.Range(0f, 360f), FxPpu, 24f);
        }

        void OnEnemyDied(Enemy enemy)
        {
            if (enemy == null) return;
            if (enemy.IsBoss) Fx("fx_explosion_fire_64_a_TEMP", enemy.HitPoint, 0f, 20f, 14f);
            else Fx("fx_explosion_frost_48_TEMP", enemy.HitPoint, 0f, FxPpu, 16f);
        }

        static Vector2 Body(PlayerMotor motor) => (Vector2)motor.transform.position + Vector2.up * 0.1f;
        static Vector2 Feet(PlayerMotor motor) => (Vector2)motor.transform.position + Vector2.down * 0.6f;

        /// <summary>한 줄 띠 그림(칸은 정사각형, 한 변 = 그림 높이)을 한 번 재생하고 지운다.</summary>
        void Fx(string name, Vector2 at, float angle, float ppu, float fps)
        {
            var frames = FxFrames(name, ppu);
            if (frames == null || frames.Length == 0) return;
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 0f, angle));
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerID = sortingLayer;
            sr.sortingOrder = 30000; // 캐릭터와 몹 위에 그린다
            var player = go.AddComponent<FxPlayer_TEMP>();
            player.Play(sr, frames, fps);
        }

        Sprite[] FxFrames(string name, float ppu)
        {
            string key = name + "|" + ppu;
            if (fxCache.TryGetValue(key, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(Root + name);
            Sprite[] result = null;
            if (tex == null) Debug.LogWarning($"[NKFreeAssets_TEMP] 이펙트 그림이 없다: {name}");
            else
            {
                tex.filterMode = FilterMode.Point;
                int size = tex.height, count = Mathf.Max(1, tex.width / size);
                result = new Sprite[count];
                for (int i = 0; i < count; i++)
                    result[i] = Sprite.Create(tex, new Rect(i * size, 0, size, size), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            }
            fxCache[key] = result;
            return result;
        }
    }

    /// <summary>TEMP: 이펙트 한 번 재생 후 지우기.</summary>
    public class FxPlayer_TEMP : MonoBehaviour
    {
        SpriteRenderer target;
        Sprite[] frames;
        float fps;
        float time;

        public void Play(SpriteRenderer target, Sprite[] frames, float fps)
        {
            this.target = target;
            this.frames = frames;
            this.fps = Mathf.Max(1f, fps);
            target.sprite = frames[0];
        }

        void Update()
        {
            if (frames == null) return;
            time += Time.deltaTime;
            int i = Mathf.FloorToInt(time * fps);
            if (i >= frames.Length)
            {
                Destroy(gameObject);
                return;
            }
            target.sprite = frames[i];
        }
    }
}
