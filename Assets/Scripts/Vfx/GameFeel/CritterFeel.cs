using System;
using System.Collections.Generic;
using AstralKin.Enemies;
using AstralKin.Player;
using AstralKin.Rooms;
using UnityEngine;

namespace AstralKin.Vfx
{
    /// <summary>
    /// 작은 생물 (GameFeel 13번): 방마다 그 맵의 작은 생물이 한두 마리 돌아다닌다. 보여 주기만 하고 충돌·판정·보상이 없다.
    /// - 평소: 제자리에서 쉬다가 가끔 가까운 곳으로 옮겨 간다. 나는 것(나비·나방)은 계속 날갯짓하며 떠 있다.
    /// - 플레이어나 몹이 가까이 오면 반대쪽으로 달아난다.
    /// - 싸움이 시작되면 가장 가까운 벽 쪽으로 달아나 숨고, 방을 깨면 조금 뒤에 다시 나온다 (나올 때 작은 먼지).
    /// 맵마다 한 종: 1맵 별나비, 2맵 달먼지 토끼, 3맵 꼬마 게, 4맵 조약돌 벌레, 5맵 불씨 도마뱀, 블랙홀 금빛 나방.
    /// 그림: Assets/Art/Effects/Feel/Resources/FeelFx/critter_*.png (32x32 칸이 가로로 이어진 그림, 0번 칸 = 쉬는 모습, 오른쪽을 본다).
    /// 12/10 PixelLab으로 기존 작은 몹(안개 물고기)을 스타일 기준으로 뽑았다. 일부러 몹보다 훨씬 작게(10~18픽셀) 해서 적과 헷갈리지 않게 했다.
    /// 자리는 방 번호로 정하지만 그 뒤 움직임은 PC마다 따로 논다 (같이 맞출 필요가 없는 배경). 수치는 TEMP.
    /// </summary>
    public class CritterFeel : MonoBehaviour
    {
        const float PPU = 32f;

        struct Species
        {
            public string File;
            public int Frames;
            public float Fps;
            public bool Flies;
            public float Speed, FleeSpeed;
            /// <summary>그림 칸 안에서 발(나는 것은 그림자 자리)이 있는 높이 (칸 아래에서 잰 픽셀).</summary>
            public float FootPx;

            public Species(string file, int frames, float fps, bool flies, float speed, float fleeSpeed, float footPx)
            {
                File = file; Frames = frames; Fps = fps; Flies = flies; Speed = speed; FleeSpeed = fleeSpeed; FootPx = footPx;
            }
        }

        // 테마 에셋 이름(Theme_...) → 종
        static readonly Dictionary<string, Species> ByTheme = new Dictionary<string, Species>
        {
            { "Theme_StardustForest", new Species("critter_butterfly", 5, 10f, true, 0.7f, 3.2f, 4f) },
            { "Theme_MoonFarSide", new Species("critter_bunny", 7, 12f, false, 1.2f, 4.2f, 10f) },
            { "Theme_NebulaSea", new Species("critter_crab", 5, 12f, false, 1.0f, 3.6f, 11f) },
            { "Theme_RingDebris", new Species("critter_pillbug", 5, 10f, false, 0.8f, 3.2f, 11f) },
            { "Theme_DyingStar", new Species("critter_newt", 7, 14f, false, 1.3f, 4.6f, 10f) },
            { "Theme_BlackHole", new Species("critter_moth", 5, 10f, true, 0.7f, 3.2f, 4f) },
        };

        const float PerScreen = 1.4f;           // 화면 한 장 넓이에 몇 마리
        const float ScareRadius = 2.3f;         // 이 안에 누가 오면 달아난다 (유닛)
        const float CalmRadius = 3.6f;          // 이만큼 멀어져야 다시 쉰다
        const float HideAfter = 0.9f;           // 싸움이 시작되고 이만큼 달아난 뒤 숨는다

        enum Mode { Rest, Wander, Flee, Hidden }

        static readonly Dictionary<string, Sprite[]> frameCache = new Dictionary<string, Sprite[]>();
        static readonly HashSet<string> missing = new HashSet<string>();
        static readonly Dictionary<Material, Material> unlitCopies = new Dictionary<Material, Material>();
        static readonly int EmisLoId = Shader.PropertyToID("_EmisLo"), EmisHiId = Shader.PropertyToID("_EmisHi");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            frameCache.Clear();
            missing.Clear();
            unlitCopies.Clear();
        }

        Species sp;
        Sprite[] frames;
        SpriteRenderer sr;
        Room room;
        Func<int, int, bool> blocked;
        int w, h;
        Transform origin;       // 방 꾸미기 층 (방 가운데가 0,0)
        System.Random rng;
        Vector2 pos, goal;      // 방 안 자리 (방 가운데 기준, 유닛)
        Mode mode;
        float modeUntil, animTime, fightSeenAt = -1f, comeBackAt = -1f;
        bool faceLeft;

        /// <summary>방 꾸미기(DungeonSkin)가 방을 다 칠한 뒤 부른다. blocked = 방 왼쪽 아래 기준 픽셀 자리가 벽·장애물인지.</summary>
        public static void Spawn(Transform layer, DungeonTheme theme, Room room, int w, int h, int seed, Func<int, int, bool> blocked, Material material)
        {
            if (theme == null || layer == null || !ByTheme.TryGetValue(theme.name, out var sp)) return;
            var frames = Frames(sp);
            if (frames == null) return;
            material = NoGlow(material);
            var rng = new System.Random(seed ^ 0x51c7);
            float screens = (w * h) / (640f * 360f);
            int count = Mathf.Clamp(Mathf.RoundToInt(PerScreen * screens + (float)rng.NextDouble() - 0.5f), 0, 6);
            for (int n = 0; n < count; n++)
            {
                // 벽에서 한 칸 넘게 떨어진 바닥
                bool found = false;
                int x = 0, y = 0;
                for (int tries = 0; tries < 40 && !found; tries++)
                {
                    x = rng.Next(64, Mathf.Max(65, w - 64));
                    y = rng.Next(64, Mathf.Max(65, h - 64));
                    found = !blocked(x, y) && !blocked(x - 20, y) && !blocked(x + 20, y) && !blocked(x, y - 20) && !blocked(x, y + 24);
                }
                if (!found) continue;
                var go = new GameObject(sp.File);
                go.transform.SetParent(layer, false);
                var c = go.AddComponent<CritterFeel>();
                c.sp = sp;
                c.frames = frames;
                c.room = room;
                c.blocked = blocked;
                c.w = w; c.h = h;
                c.origin = layer;
                c.rng = new System.Random(seed ^ (n * 7919 + 13));
                c.pos = new Vector2((x - w / 2f) / PPU, (y - h / 2f) / PPU);
                c.sr = go.AddComponent<SpriteRenderer>();
                c.sr.sprite = frames[0];
                if (material != null) c.sr.sharedMaterial = material;
                c.faceLeft = rng.Next(2) == 0;
                c.animTime = (float)rng.NextDouble() * 4f; // 같은 방의 나비들이 똑같이 날갯짓하지 않게
                c.Rest(1f + (float)rng.NextDouble() * 3f);
                c.Place();
            }
        }

        // 맵 소품 재질(MoodLit)은 밝고 채도 높은 픽셀을 '스스로 빛나는 부분'으로 보고 어둡게 하지 않고 블룸까지 건다.
        // 생물(분홍 게, 하늘색 나비)이 그 판정에 걸려 하얗게 빛나 보여서 (12/10 PC 확인), 생물용 복사본에서는 그 판정을 끈다.
        static Material NoGlow(Material src)
        {
            if (src == null || !src.HasProperty(EmisLoId)) return src;
            if (unlitCopies.TryGetValue(src, out var got) && got != null) return got;
            var m = new Material(src) { name = src.name + " (작은 생물)" };
            m.SetFloat(EmisLoId, 1f);
            m.SetFloat(EmisHiId, 1.01f);
            unlitCopies[src] = m;
            return m;
        }

        static Sprite[] Frames(Species s)
        {
            if (frameCache.TryGetValue(s.File, out var got)) return got;
            if (missing.Contains(s.File)) return null;
            var tex = Resources.Load<Texture2D>("FeelFx/" + s.File);
            if (tex == null || tex.width < 32 * s.Frames || tex.height < 32)
            {
                missing.Add(s.File);
                Debug.LogWarning("[CritterFeel] 그림을 못 찾았거나 크기가 다릅니다: FeelFx/" + s.File);
                return null;
            }
            var frames = new Sprite[s.Frames];
            // 발 자리를 기준점으로: 자리(y)로 앞뒤 순서를 정할 때 발이 기준이 된다
            var pivot = new Vector2(0.5f, s.FootPx / 32f);
            for (int f = 0; f < s.Frames; f++)
            {
                frames[f] = Sprite.Create(tex, new Rect(f * 32, tex.height - 32, 32, 32), pivot, PPU, 0, SpriteMeshType.FullRect);
                frames[f].name = s.File + "_" + f;
            }
            frameCache[s.File] = frames;
            return frames;
        }

        void Rest(float seconds)
        {
            mode = Mode.Rest;
            modeUntil = Time.time + seconds;
        }

        void Update()
        {
            if (sr == null) return;
            bool on = GameFeel.On(GameFeel.Critters);
            if (!on)
            {
                if (sr.enabled) sr.enabled = false;
                return;
            }
            float now = Time.time, dt = Time.deltaTime;
            bool fighting = room != null && room.CurrentState == Room.State.Fighting;

            // 싸움: 시작되면 벽 쪽으로 달아나 숨고, 끝나면 조금 뒤에 돌아온다
            if (fighting)
            {
                if (fightSeenAt < 0f)
                {
                    fightSeenAt = now;
                    comeBackAt = -1f;
                    if (mode != Mode.Hidden) FleeTo(NearestWallDirection(), 2.5f);
                }
                // 달아나다 멈춘 자리(벽 쪽이나 막힌 곳)에서 숨는다. 바닥 한가운데서 사라지지 않게, 멈출 때까지 최대 2.5초 기다린다.
                float since = now - fightSeenAt;
                if (mode != Mode.Hidden && since > HideAfter && ((goal - pos).sqrMagnitude < 0.01f || since > 2.5f)) Hide();
            }
            else if (fightSeenAt >= 0f)
            {
                fightSeenAt = -1f;
                comeBackAt = now + 1.5f + (float)rng.NextDouble() * 3f;
            }
            if (mode == Mode.Hidden)
            {
                if (!fighting && (comeBackAt < 0f || now >= comeBackAt)) ComeBack();
                else return;
            }
            if (!sr.enabled) sr.enabled = true;

            // 가까이 온 것에게서 달아난다
            Vector2 world = (Vector2)origin.position + pos;
            if (mode != Mode.Flee && Threat(world, ScareRadius, out Vector2 away)) FleeTo(away, 1.6f);

            float speed = 0f;
            switch (mode)
            {
                case Mode.Rest:
                    if (now >= modeUntil)
                    {
                        // 가까운 곳으로 조금 옮겨 간다
                        float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float d = 0.6f + (float)rng.NextDouble() * 1.2f;
                        goal = pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * d;
                        mode = Mode.Wander;
                        modeUntil = now + 3f;
                    }
                    break;
                case Mode.Wander:
                    speed = sp.Speed;
                    if (now >= modeUntil || (goal - pos).sqrMagnitude < 0.01f) Rest(1.5f + (float)rng.NextDouble() * 3.5f);
                    break;
                case Mode.Flee:
                    speed = sp.FleeSpeed;
                    if ((goal - pos).sqrMagnitude < 0.01f || now >= modeUntil)
                    {
                        if (!fighting && Threat(world, CalmRadius, out away)) FleeTo(away, 1.4f);
                        else if (!fighting) Rest(1f + (float)rng.NextDouble() * 2f);
                    }
                    break;
            }

            bool moved = false;
            if (speed > 0f)
            {
                Vector2 to = goal - pos;
                float dist = to.magnitude;
                if (dist > 0.001f)
                {
                    Vector2 step = to / dist * Mathf.Min(dist, speed * dt);
                    Vector2 next = pos + step;
                    if (Walkable(next))
                    {
                        pos = next;
                        moved = true;
                        if (Mathf.Abs(step.x) > 0.0001f) faceLeft = step.x < 0f;
                    }
                    else goal = pos; // 벽에 막히면 거기서 멈춘다
                }
            }

            // 그림: 움직일 때와 나는 것은 계속 넘기고, 땅 위에서 쉴 때는 쉬는 모습
            if (moved || sp.Flies)
            {
                animTime += dt * (mode == Mode.Flee ? 1.5f : 1f);
                int n = frames.Length - 1;
                sr.sprite = frames[1 + Mathf.FloorToInt(animTime * sp.Fps) % n];
            }
            else
            {
                animTime = 0f;
                sr.sprite = frames[0];
            }
            sr.flipX = faceLeft;
            Place();
        }

        void Place()
        {
            // 그림 픽셀에 맞춘다. 앞뒤 순서는 발 높이로 (캐릭터·소품과 같은 방식).
            var p = new Vector3(Mathf.Round(pos.x * PPU) / PPU, Mathf.Round(pos.y * PPU) / PPU, 0f);
            transform.localPosition = p;
            sr.sortingOrder = Mathf.RoundToInt(-transform.position.y * PPU);
        }

        void FleeTo(Vector2 dir, float distance)
        {
            if (dir.sqrMagnitude < 0.0001f) dir = faceLeft ? Vector2.left : Vector2.right;
            dir.Normalize();
            // 막힌 쪽이면 조금씩 돌려 가며 갈 수 있는 쪽을 찾는다
            for (int k = 0; k < 7; k++)
            {
                float turn = (k + 1) / 2 * 30f * (k % 2 == 0 ? 1f : -1f);
                Vector2 d = k == 0 ? dir : (Vector2)(Quaternion.Euler(0f, 0f, turn) * dir);
                if (!Walkable(pos + d * 0.5f)) continue;
                goal = pos + d * distance;
                mode = Mode.Flee;
                modeUntil = Time.time + 1.4f;
                return;
            }
            goal = pos;
            mode = Mode.Flee;
            modeUntil = Time.time + 0.4f;
        }

        void Hide()
        {
            mode = Mode.Hidden;
            // 땅에 사는 것은 작은 먼지를 남기고 숨는다 (구멍·풀숲으로 들어간 느낌). 나는 것은 그냥 날아가 버린 걸로 둔다.
            if (!sp.Flies && sr.enabled && ScreenJuice.Enabled) FeelFxArt.Play(FeelFxArt.StepDust, transform.position, sr.sortingLayerID, sr.sortingOrder - 1);
            sr.enabled = false;
        }

        void ComeBack()
        {
            comeBackAt = -1f;
            sr.enabled = true;
            Rest(0.8f + (float)rng.NextDouble() * 2f);
            Place();
            if (!sp.Flies && ScreenJuice.Enabled) FeelFxArt.Play(FeelFxArt.StepDust, transform.position, sr.sortingLayerID, sr.sortingOrder - 1);
        }

        // 가까이 있는 플레이어·몹 중 가장 가까운 것의 반대 방향.
        bool Threat(Vector2 world, float radius, out Vector2 away)
        {
            away = Vector2.zero;
            float best = radius * radius;
            bool any = false;
            var players = PlayerNetwork.All;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i] == null) continue;
                Vector2 d = world - (Vector2)players[i].transform.position;
                if (d.sqrMagnitude < best) { best = d.sqrMagnitude; away = d; any = true; }
            }
            if (players.Count == 0 && PlayerMotor.Local != null)
            {
                Vector2 d = world - (Vector2)PlayerMotor.Local.transform.position;
                if (d.sqrMagnitude < best) { best = d.sqrMagnitude; away = d; any = true; }
            }
            var alive = Enemy.Alive;
            for (int i = 0; i < alive.Count; i++)
            {
                if (alive[i] == null || alive[i].IsDead) continue;
                Vector2 d = world - (Vector2)alive[i].transform.position;
                if (d.sqrMagnitude < best) { best = d.sqrMagnitude; away = d; any = true; }
            }
            return any;
        }

        bool Walkable(Vector2 p)
        {
            int x = Mathf.RoundToInt(p.x * PPU + w / 2f), y = Mathf.RoundToInt(p.y * PPU + h / 2f);
            if (x < 40 || y < 40 || x > w - 40 || y > h - 40) return false;
            // 나는 것도 벽 위로는 안 넘어간다 (벽 그림 뒤로 사라지면 어색하다)
            return !blocked(x, y) && !blocked(x - 8, y) && !blocked(x + 8, y) && !blocked(x, y + 10);
        }

        Vector2 NearestWallDirection()
        {
            float left = pos.x + w / 2f / PPU, right = w / 2f / PPU - pos.x, down = pos.y + h / 2f / PPU, up = h / 2f / PPU - pos.y;
            float m = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
            if (m == left) return Vector2.left;
            if (m == right) return Vector2.right;
            return m == down ? Vector2.down : Vector2.up;
        }
    }
}
