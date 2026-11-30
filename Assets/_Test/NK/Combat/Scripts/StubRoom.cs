using AstralKin.Combat;
using AstralKin.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AstralKin.TestNK
{
    /// <summary>
    /// TEMP: SH의 방·방 클리어 판정이 나오면 교체.
    /// 적을 두 차례 소환하고, 모두 쓰러뜨리면 "방 클리어"와 걸린 시간을 보여 준다.
    /// Backspace: 처음부터 다시. F2: 피격 점멸 켜기/끄기. F3: 히트스톱 켜기/끄기.
    /// </summary>
    public class StubRoom : MonoBehaviour
    {
        [System.Serializable]
        public class Wave
        {
            public int melee = 3;
            public int ranged = 1;
        }

        public Wave[] waves = { new Wave { melee = 3, ranged = 1 }, new Wave { melee = 2, ranged = 2 } };
        public Vector2 spawnArea = new Vector2(8f, 3.5f);
        public float minDistanceFromPlayer = 4f;
        public Sprite meleeSprite;
        public Sprite rangedSprite;

        int waveIndex = -1;
        float startTime;
        float clearTime = -1f;
        PlayerHealth playerHealth;
        float downAt = -1f;

        public bool Cleared => clearTime >= 0f;
        public float Elapsed => (Cleared ? clearTime : Time.time) - startTime;
        public int WaveNumber => Mathf.Min(waveIndex + 1, waves.Length);
        public int WaveCount => waves.Length;

        void Start()
        {
            startTime = Time.time;
            playerHealth = PlayerMotor.Local != null ? PlayerMotor.Local.GetComponent<PlayerHealth>() : null;
            if (playerHealth != null) playerHealth.Downed += () => downAt = Time.time;
            NextWave();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.backspaceKey.wasPressedThisFrame) Restart();
                if (kb.f2Key.wasPressedThisFrame) HitFlash.Enabled = !HitFlash.Enabled;
                if (kb.f3Key.wasPressedThisFrame) HitStop.Enabled = !HitStop.Enabled;
            }
            if (downAt > 0f && Time.time - downAt > 2f)
            {
                // TEMP: 쓰러짐·일으키기(3단계) 전까지는 2초 뒤 그 자리에서 다시 일어난다.
                downAt = -1f;
                playerHealth.ResetFull();
                PlayerMotor.Local.InputEnabled = true;
            }
            if (Cleared) return;
            if (StubEnemy.Alive.Count == 0 && waveIndex >= 0) NextWave();
        }

        static void Restart()
        {
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(scene.buildIndex);
#endif
        }

        void NextWave()
        {
            waveIndex++;
            if (waveIndex >= waves.Length)
            {
                clearTime = Time.time;
                return;
            }
            var w = waves[waveIndex];
            for (int i = 0; i < w.melee; i++) Spawn(StubEnemy.Kind.Melee);
            for (int i = 0; i < w.ranged; i++) Spawn(StubEnemy.Kind.Ranged);
        }

        void Spawn(StubEnemy.Kind kind)
        {
            Vector2 p = Vector2.zero;
            Vector2 playerPos = PlayerMotor.Local != null ? (Vector2)PlayerMotor.Local.transform.position : Vector2.zero;
            for (int tries = 0; tries < 20; tries++)
            {
                p = new Vector2(Random.Range(-spawnArea.x, spawnArea.x), Random.Range(-spawnArea.y, spawnArea.y));
                if (Vector2.Distance(p, playerPos) >= minDistanceFromPlayer) break;
            }
            var go = new GameObject(kind == StubEnemy.Kind.Melee ? "StubEnemy_Melee (TEMP)" : "StubEnemy_Ranged (TEMP)");
            go.transform.position = p;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = kind == StubEnemy.Kind.Melee ? meleeSprite : rangedSprite;
            if (sr.sprite == null)
            {
                sr.sprite = ProceduralSprites.Circle(32);
                sr.color = kind == StubEnemy.Kind.Melee ? new Color(0.9f, 0.35f, 0.45f) : new Color(1f, 0.6f, 0.25f);
            }
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.35f;
            col.offset = new Vector2(0f, 0.35f);
            go.AddComponent<YSort>();
            go.AddComponent<HitFlash>();
            var e = go.AddComponent<StubEnemy>();
            e.kind = kind;
            if (kind == StubEnemy.Kind.Ranged)
            {
                e.maxHealth = 30f;
                e.moveSpeed = 1.6f;
            }
        }
    }
}
