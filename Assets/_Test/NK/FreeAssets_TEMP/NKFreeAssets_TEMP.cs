using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP (NK 12/4): 임시 무료 에셋을 플레이어 쪽에 입힌다. 출처와 라이선스는 같은 폴더의 CREDITS_TEMP.md.
    /// - 전투 이펙트: 진화·몹 피격·몹 처치·아이템 효과 때 무료 이펙트 애니메이션을 원래 임시 도형 위에 겹쳐 띄운다.
    ///   12/7 SH: 무료 전사 그림(Tiny Questers, 재배포 금지라 공개 저장소에 둘 수 없음)을 뺐다. 플레이어 그림은 별의 아이 그대로다.
    ///   기본 공격·강공격·Q·E·R·대시·피격·일어남 이펙트도 뺐다 (별의 아이 별자리 검·스킬·피격·쓰러짐 이펙트와 겹친다).
    /// 그림은 Resources/NKFree_TEMP에 있다. 그림이 없으면 아무 일도 하지 않는다.
    /// 실제 게임 프리팹과 NK 본 코드는 고치지 않았다. 최종 그림(SH)이 나오면 이 폴더째 지운다.
    /// 소리와 1~5맵 몹은 SH의 FreeAssets_TEMP가 Resources/Free_TEMP/skins_TEMP.txt를 읽어 입힌다 (이 폴더에 같이 있다).
    /// 던전 타일, 마을 땅·장식·NPC, 상점 주인은 NKWorldSkin_TEMP가 입힌다.
    /// </summary>
    public class NKFreeAssets_TEMP : MonoBehaviour
    {
        const string Root = "NKFree_TEMP/";
        /// <summary>이펙트 그림 1픽셀 = 1/32유닛 (게임과 같은 크기).</summary>
        const float FxPpu = 32f;

        static NKFreeAssets_TEMP instance;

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
            if (Resources.Load<Texture2D>(Root + "fx_hit_spark_white_32_TEMP") == null) return; // 임시 에셋을 넣지 않았으면 켜지 않는다
            var go = new GameObject("NKFreeAssets_TEMP");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<NKFreeAssets_TEMP>();
        }

        void LateUpdate()
        {
            foreach (var motor in FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None))
            {
                if (motor == null) continue;
                HookPlayer(motor);
            }
            WatchEnemies();
        }

        // ---- 이펙트 ----

        void HookPlayer(PlayerMotor motor)
        {
            if (!hookedPlayers.Add(motor)) return;
            var sr = motor.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sortingLayer = sr.sortingLayerID;
            var form = motor.GetComponent<PlayerForm>();
            if (form != null)
                form.FormChanged += (previous, current) =>
                {
                    if (previous != null && current != null && current.tier > previous.tier) Fx("fx_foozle_portal_TEMP", Body(motor), 0f, FxPpu, 12f);
                };
            var combat = motor.GetComponent<PlayerCombat>();
            if (combat != null) combat.CastStarted += (kind, position, aim, scale, seed) => OnCast(kind.ToString(), position);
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
