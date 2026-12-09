using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.Player;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 반응하는 소품 (GameFeel 12번). 방을 꾸미는 작은 소품(DungeonSkin.PlaceDecor) 중에서:
    /// - 풀·꽃·산호 같은 부드러운 것은 플레이어나 몹이 스치면 지나간 쪽으로 1~2픽셀 기울었다 되돌아온다. 공격이 스쳐도 흔들린다.
    /// - 수정·얼음·버섯 같은 잘 깨지는 것은 기본 공격·강공격에 맞거나 구르기로 지나가면 부서진다:
    ///   그 소품 그림의 색으로 된 조각이 튀고, 먼지가 한 번 일고, 밑동만 남는다.
    /// 새 그림 없이 지금 소품 그림에서 만든다 (기운 그림·밑동 그림은 SpriteSquash가 픽셀 단위로 만들어 둔다. 늘리거나 돌리지 않는다).
    /// 각자 화면에서만 보여 주고 충돌·보상은 없다. 여럿이 할 때도 모든 PC가 같은 공격 신호(PlayerMotor.ActionPlayed)를 받으므로 거의 같이 부서진다.
    /// 어떤 소품이 어느 쪽인지는 그림 이름으로 정한다 (아래 표). 표에 없는 것(돌, 파편 등)은 그대로 둔다. 수치는 TEMP.
    /// </summary>
    public class DecorFeel : MonoBehaviour
    {
        enum Kind { None, Sway, Break }

        // 그림 이름 → 종류 (Assets/Art/Props/Dungeon)
        static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind>
        {
            // 1맵 별가루 숲: 별꽃·풀·꽃·덩굴·보라 덤불은 흔들리고, 파란 버섯은 부서진다
            { "StardustForest_Decor_02", Kind.Sway }, { "StardustForest_Decor_04", Kind.Sway }, { "StardustForest_Decor_05", Kind.Sway },
            { "StardustForest_Decor_07", Kind.Sway }, { "StardustForest_Decor_09", Kind.Sway }, { "StardustForest_Decor_06", Kind.Break },
            // 성운의 바다: 산호는 흔들리고, 수정은 부서진다
            { "NebulaSea_Decor_03", Kind.Sway }, { "NebulaSea_Decor_01", Kind.Break }, { "NebulaSea_Decor_04", Kind.Break }, { "NebulaSea_Decor_08", Kind.Break },
            // 달의 뒷면: 얼음 수정
            { "MoonFarSide_Decor_02", Kind.Break }, { "MoonFarSide_Decor_09", Kind.Break },
            // 고리 파편 지대: 얼음 덩어리, 수정
            { "RingDebris_Decor_02", Kind.Break }, { "RingDebris_Decor_06", Kind.Break },
            // 죽어 가는 별: 불씨 수정
            { "DyingStar_Decor_06", Kind.Break }, { "DyingStar_Decor_09", Kind.Break },
            // 블랙홀: 호박빛 수정
            { "BlackHole_Decor_01", Kind.Break }, { "BlackHole_Decor_08", Kind.Break },
        };

        const float PPU = 32f;
        const float ActiveRange = 16f;          // 내 캐릭터에서 이 거리 안의 소품만 살핀다 (유닛)
        const float TouchY = 0.28f;             // 발 높이 차이가 이 안이면 스친 것
        const float SwayGap = 0.45f;            // 한 번 흔들린 뒤 다시 흔들릴 때까지
        // 흔들림: 2px → 1px → 반대로 1px → 제자리
        const float Sway1 = 0.08f, Sway2 = 0.15f, Sway3 = 0.25f;
        const float CutDelay = 0.09f;           // 공격 동작이 시작되고 칼이 닿을 때까지
        const float AttackRange = 1.7f, AttackArc = 120f, HeavyRange = 2.3f, HeavyArc = 170f;
        const float BodyHeight = 0.6f;          // 공격이 나가는 몸 높이 (PlayerCombat과 같은 값)
        const float DashRadius = 0.45f;
        const int ShardCount = 12;

        class Item
        {
            public SpriteRenderer sr;
            public Sprite original;
            public Kind kind;
            public Vector2 feet;
            public float halfWidth;
            public float swayAt = -10f;
            public int swayDir, lean;
            public bool touched, broken;
        }

        struct Cut
        {
            public float at;
            public PlayerMotor motor;
            public Vector2 facing;
            public bool heavy;
        }

        static DecorFeel instance;
        static readonly List<Item> items = new List<Item>();

        readonly List<Cut> cuts = new List<Cut>();
        readonly Dictionary<PlayerMotor, System.Action<PlayerAction, Vector2, float>> hooked = new Dictionary<PlayerMotor, System.Action<PlayerAction, Vector2, float>>();
        readonly List<PlayerMotor> motors = new List<PlayerMotor>();
        readonly List<PlayerMotor> gone = new List<PlayerMotor>();
        readonly List<Vector2> movers = new List<Vector2>();
        readonly Color32[] shardColors = new Color32[ShardCount];
        int sweep;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            items.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("DecorFeel (runtime)");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DecorFeel>();
        }

        /// <summary>방 꾸미기가 작은 소품을 놓을 때마다 알린다. 표에 있는 그림만 받아 둔다.</summary>
        public static void Register(SpriteRenderer sr)
        {
            if (sr == null || sr.sprite == null) return;
            if (!Kinds.TryGetValue(sr.sprite.name, out var kind) || kind == Kind.None) return;
            items.Add(new Item
            {
                sr = sr,
                original = sr.sprite,
                kind = kind,
                feet = sr.transform.position,
                halfWidth = sr.sprite.rect.width / PPU / 2f
            });
        }

        void Update()
        {
            // 사라진 소품(방이 다시 지어지거나 판이 끝남)은 조금씩 지운다
            for (int n = 0; n < 8 && items.Count > 0; n++)
            {
                sweep = (sweep + 1) % items.Count;
                if (items[sweep].sr == null)
                {
                    items[sweep] = items[items.Count - 1];
                    items.RemoveAt(items.Count - 1);
                }
            }

            CollectPlayers();
            if (!GameFeel.On(GameFeel.Props))
            {
                cuts.Clear();
                RestoreAll();
                return;
            }
            if (items.Count == 0 || motors.Count == 0) { cuts.Clear(); return; }

            var me = PlayerMotor.Local != null ? PlayerMotor.Local : motors[0];
            Vector2 centre = me.transform.position;
            float now = Time.time;

            // 스칠 수 있는 것들의 발 자리: 플레이어와 살아 있는 몹
            movers.Clear();
            for (int i = 0; i < motors.Count; i++) movers.Add(motors[i].transform.position);
            var alive = Enemy.Alive;
            for (int i = 0; i < alive.Count; i++)
                if (alive[i] != null && !alive[i].IsDead && !alive[i].IsBoss) movers.Add(alive[i].transform.position);

            // 닿을 때가 된 공격
            for (int c = cuts.Count - 1; c >= 0; c--)
            {
                if (now < cuts[c].at) continue;
                var cut = cuts[c];
                cuts.RemoveAt(c);
                if (cut.motor != null) ApplyCut(cut, now);
            }

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.sr == null || it.broken) continue;
                if ((it.feet - centre).sqrMagnitude > ActiveRange * ActiveRange) continue;

                // 스쳤는지: 이번 프레임에 새로 들어온 것이 있으면 그쪽에서 밀린다
                bool touching = false;
                float from = 0f;
                for (int m = 0; m < movers.Count; m++)
                {
                    Vector2 d = movers[m] - it.feet;
                    if (Mathf.Abs(d.y) > TouchY || Mathf.Abs(d.x) > it.halfWidth + 0.2f) continue;
                    touching = true;
                    from = d.x;
                    break;
                }
                if (touching && !it.touched)
                {
                    if (it.kind == Kind.Sway) Sway(it, from <= 0f ? 1 : -1, now);
                }
                it.touched = touching;

                // 구르기·대시로 지나가면 깨지는 것은 부서진다
                if (it.kind == Kind.Break)
                {
                    for (int m = 0; m < motors.Count; m++)
                    {
                        if (motors[m].Animator == null || motors[m].Animator.Current != PlayerAction.Dash) continue;
                        if (((Vector2)motors[m].transform.position - it.feet).sqrMagnitude < DashRadius * DashRadius) { Break(it); break; }
                    }
                    continue;
                }

                // 흔들림 그림
                int lean = 0;
                float t = now - it.swayAt;
                if (t >= 0f && t < Sway1) lean = 2 * it.swayDir;
                else if (t < Sway2) lean = it.swayDir;
                else if (t < Sway3) lean = -it.swayDir;
                if (lean != it.lean)
                {
                    it.lean = lean;
                    // 그림이 좌우로 뒤집혀 있으면 미는 방향도 뒤집는다
                    it.sr.sprite = lean == 0 ? it.original : SpriteSquash.Get(it.original, 0, 0, it.sr.flipX ? -lean : lean);
                }
            }
        }

        void Sway(Item it, int dir, float now)
        {
            if (now - it.swayAt < SwayGap) return;
            it.swayAt = now;
            it.swayDir = dir;
        }

        // 공격 범위(부채꼴) 안의 소품: 깨지는 것은 부서지고, 부드러운 것은 칼이 지나간 쪽으로 흔들린다.
        void ApplyCut(Cut cut, float now)
        {
            Vector2 body = (Vector2)cut.motor.transform.position + Vector2.up * BodyHeight;
            Vector2 facing = cut.facing.sqrMagnitude > 0.001f ? cut.facing.normalized : Vector2.down;
            float range = cut.heavy ? HeavyRange : AttackRange;
            float half = (cut.heavy ? HeavyArc : AttackArc) / 2f;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.sr == null || it.broken) continue;
                // 소품의 가운데쯤(발에서 조금 위)을 기준으로 잰다
                Vector2 to = it.feet + Vector2.up * 0.25f - body;
                float dist = to.magnitude;
                if (dist > range + it.halfWidth) continue;
                if (dist > 0.3f && Vector2.Angle(facing, to) > half) continue;
                if (it.kind == Kind.Break) Break(it);
                else Sway(it, to.x >= 0f ? 1 : -1, now);
            }
        }

        void Break(Item it)
        {
            it.broken = true;
            var stub = SpriteSquash.GetStub(it.original);
            if (stub == null) { it.broken = false; it.kind = Kind.None; return; } // 그림을 못 읽으면 그대로 둔다
            int layer = it.sr.sortingLayerID, order = it.sr.sortingOrder;
            int n = SpriteSquash.SampleColors(it.original, shardColors, ShardCount, it.original.GetInstanceID() ^ Time.frameCount);
            Vector2 mid = it.feet + Vector2.up * (it.original.rect.height / PPU * 0.4f);
            if (n > 0) PixelParticles.Shards(mid, shardColors, n, layer, order, it.halfWidth * 0.6f);
            FeelFxArt.Play(FeelFxArt.StepDust, it.feet, layer, order + 1, Random.value < 0.5f);
            it.sr.sprite = stub;
        }

        void RestoreAll()
        {
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.sr == null || it.broken || it.lean == 0) continue;
                it.lean = 0;
                it.sr.sprite = it.original;
            }
        }

        // 모든 플레이어의 "동작 시작" 신호를 듣는다 (다른 사람의 캐릭터도 같은 신호를 낸다).
        void CollectPlayers()
        {
            motors.Clear();
            var all = PlayerNetwork.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || !all[i].isActiveAndEnabled) continue;
                var m = all[i].GetComponent<PlayerMotor>();
                if (m != null) motors.Add(m);
            }
            if (motors.Count == 0 && PlayerMotor.Local != null) motors.Add(PlayerMotor.Local);
            for (int i = 0; i < motors.Count; i++)
            {
                var m = motors[i];
                if (hooked.ContainsKey(m)) continue;
                System.Action<PlayerAction, Vector2, float> h = (action, facing, duration) => OnAction(m, action, facing);
                m.ActionPlayed += h;
                hooked[m] = h;
            }
            if (hooked.Count > motors.Count)
            {
                gone.Clear();
                foreach (var kv in hooked) if (kv.Key == null) gone.Add(kv.Key);
                foreach (var g in gone) hooked.Remove(g);
            }
        }

        void OnAction(PlayerMotor motor, PlayerAction action, Vector2 facing)
        {
            if (!GameFeel.On(GameFeel.Props) || motor == null) return;
            if (action != PlayerAction.Attack && action != PlayerAction.Heavy) return;
            if (cuts.Count > 16) return;
            cuts.Add(new Cut { at = Time.time + CutDelay, motor = motor, facing = facing, heavy = action == PlayerAction.Heavy });
        }

        void OnDestroy()
        {
            foreach (var kv in hooked) if (kv.Key != null) kv.Key.ActionPlayed -= kv.Value;
            hooked.Clear();
        }
    }
}
