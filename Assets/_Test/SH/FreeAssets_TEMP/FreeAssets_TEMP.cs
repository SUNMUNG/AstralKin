using System;
using System.Collections.Generic;
using System.Globalization;
using AstralKin.Enemies;
using AstralKin.Inventory;
using AstralKin.Map;
using AstralKin.Meta;
using AstralKin.Player;
using AstralKin.Rooms;
using AstralKin.Shop;
using UnityEngine;

namespace AstralKin.TestSH
{
    /// <summary>
    /// TEMP: 임시 무료 에셋(CC0)을 게임에 입힌다 (테스트 기획 구현 6단계). 출처와 라이선스는 같은 폴더의 CREDITS_TEMP.md.
    /// - 몹 겉모습: 2맵부터는 1맵 몹을 그대로 쓰기 때문에, 맵마다 다른 무료 몬스터 그림으로 겉만 바꾼다 (움직임·판정은 그대로).
    /// - 소리: 공격, 피격, 처치, 방 클리어, 재화, 아이템, 진화, 맵 클리어 효과음과 배경 음악.
    /// 무엇을 어디에 쓸지는 Resources/Free_TEMP/skins_TEMP.txt에 적는다. 파일이 없거나 그림·소리가 없으면 아무 일도 하지 않는다.
    ///
    /// skins_TEMP.txt 한 줄 형식 (#으로 시작하면 주석, 칸은 빈칸으로 나눈다. 경로는 Resources/Free_TEMP/ 아래, 확장자 없이):
    ///   skin  맵(0=모든 맵)  역할(몹 설정 이름의 일부, *=아무 몹)  그림  칸너비  칸높이  방향축(cols|rows|none)  방향순서(예: DULR)  프레임수  키배율  [시작프레임]
    ///   sfx   이벤트  소리  음량
    ///   music 상태(run|boss)  소리  음량
    /// 방향축 cols: 열이 방향, 행이 프레임. rows: 행이 방향, 열이 프레임. none: 방향 없이 한 줄(시작프레임 번째 행)의 열이 프레임.
    /// 방향순서에 L이 없으면 R을 뒤집어 쓴다. 키배율: 원래 몹 그림 키의 몇 배로 그릴지.
    /// 최종 그림과 소리가 나오면 이 폴더째 지운다.
    /// </summary>
    public class FreeAssets_TEMP : MonoBehaviour
    {
        const string Root = "Free_TEMP/";

        class SkinDef
        {
            public int Map;
            public string Role;
            public string Sheet;
            public int CellW, CellH;
            public string Axis;
            public string Order;
            public int Frames;
            public float Scale;
            public int Start;
        }

        class Sound
        {
            public AudioClip Clip;
            public float Volume;
            public float LastAt = -10f;
        }

        static FreeAssets_TEMP instance;

        readonly List<SkinDef> skins = new List<SkinDef>();
        readonly Dictionary<string, Sound> sounds = new Dictionary<string, Sound>();
        readonly Dictionary<string, Sound> music = new Dictionary<string, Sound>();
        readonly Dictionary<string, Sprite[][]> sheetCache = new Dictionary<string, Sprite[][]>();
        readonly HashSet<Enemy> seen = new HashSet<Enemy>();
        readonly List<Enemy> scratch = new List<Enemy>();

        AudioSource sfxSource, musicSource;
        string musicState = "";
        PlayerMotor hookedMotor;
        PlayerHealth hookedHealth;
        PlayerInventory hookedInventory;
        PlayerForm hookedForm;
        Room hookedRoom;
        int lastCurrency;
        int skinned;
        float nextListenerCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var config = Resources.Load<TextAsset>(Root + "skins_TEMP");
            if (config == null) return; // 임시 에셋을 넣지 않았으면 켜지 않는다
            var go = new GameObject("FreeAssets_TEMP");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<FreeAssets_TEMP>();
            instance.Load(config.text);
        }

        // ---- 설정 읽기 ----

        void Load(string text)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;

            foreach (var raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var p = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                try
                {
                    switch (p[0])
                    {
                        case "skin":
                            skins.Add(new SkinDef
                            {
                                Map = int.Parse(p[1]), Role = p[2], Sheet = p[3], CellW = int.Parse(p[4]), CellH = int.Parse(p[5]),
                                Axis = p[6], Order = p[7].ToUpperInvariant(), Frames = Mathf.Max(1, int.Parse(p[8])),
                                Scale = float.Parse(p[9], CultureInfo.InvariantCulture), Start = p.Length > 10 ? int.Parse(p[10]) : 0
                            });
                            break;
                        case "sfx":
                        case "music":
                            var clip = Resources.Load<AudioClip>(Root + p[2]);
                            if (clip == null) { Debug.LogWarning($"[FreeAssets_TEMP] 소리가 없다: {p[2]}"); break; }
                            (p[0] == "sfx" ? sounds : music)[p[1]] = new Sound { Clip = clip, Volume = float.Parse(p[3], CultureInfo.InvariantCulture) };
                            break;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[FreeAssets_TEMP] skins_TEMP.txt 줄을 읽지 못했다: \"{line}\" ({e.Message})");
                }
            }
            Debug.Log($"[FreeAssets_TEMP] 몹 겉모습 {skins.Count}줄, 효과음 {sounds.Count}개, 음악 {music.Count}개");

            RunDirector.FloorCleared += OnFloorCleared;
            RunDirector.RunCleared += OnRunCleared;
            RunSummary.Settled += OnSettled;
            RunCurrency.Changed += OnCurrencyChanged;
            lastCurrency = RunCurrency.Amount;
        }

        void OnDestroy()
        {
            RunDirector.FloorCleared -= OnFloorCleared;
            RunDirector.RunCleared -= OnRunCleared;
            RunSummary.Settled -= OnSettled;
            RunCurrency.Changed -= OnCurrencyChanged;
            HookPlayer(null);
            HookRoom(null);
        }

        // ---- 매 프레임 ----

        void Update()
        {
            // 소리를 들을 것이 씬에 없으면 하나 만든다 (시험 씬과 마을 씬에는 없다). 1초마다 확인한다
            if (Time.unscaledTime >= nextListenerCheck)
            {
                nextListenerCheck = Time.unscaledTime + 1f;
                // 씬 카메라에 이미 듣는 것이 있으면 내 것은 끈다 ("2 audio listeners" 경고 방지).
                var mine = GetComponent<AudioListener>();
                bool other = false;
                foreach (var l in FindObjectsByType<AudioListener>())
                    if (l != mine && l.isActiveAndEnabled) { other = true; break; }
                if (other) { if (mine != null) mine.enabled = false; }
                else if (mine == null) gameObject.AddComponent<AudioListener>();
                else mine.enabled = true;
            }

            HookPlayer(PlayerMotor.Local);
            HookRoom(Room.Current);
            WatchEnemies();
            UpdateMusic();
        }

        void WatchEnemies()
        {
            if (Enemy.Alive.Count == 0)
            {
                if (seen.Count > 0) seen.Clear();
                return;
            }
            scratch.Clear();
            scratch.AddRange(Enemy.Alive);
            foreach (var e in scratch)
            {
                if (e == null || !seen.Add(e)) continue;
                e.Damaged += OnEnemyDamaged;
                e.Died += OnEnemyDied;
                TrySkin(e);
            }
        }

        // ---- 몹 겉모습 ----

        void TrySkin(Enemy enemy)
        {
            if (skins.Count == 0) return;
            var run = RunDirector.Instance;
            int map = run != null && run.CurrentPhase != RunDirector.Phase.Idle ? run.Floor : 0;
            if (map <= 0) return;
            // 맵 전용 보스(월식 골렘 등)는 자기 그림이 있으니 덮지 않는다. 2맵 이후에 빌려 쓰는 별빛 고목만 스킨을 씌운다.
            if (enemy.IsBoss && !(enemy is StarTreeBoss)) return;
            string name = enemy.Config != null ? enemy.Config.name : enemy.name;
            if (enemy.IsBoss) name += " Boss";
            // 역할이 맞는 줄이 아무 몹(*) 줄보다 먼저, 그 맵을 적은 줄이 모든 맵(0) 줄보다 먼저다
            SkinDef pick = null;
            int best = -1;
            foreach (var def in skins)
            {
                if (def.Map != 0 && def.Map != map) continue;
                bool any = def.Role == "*";
                if (!any && name.IndexOf(def.Role, StringComparison.OrdinalIgnoreCase) < 0) continue;
                int score = (any ? 0 : 2) + (def.Map != 0 ? 1 : 0);
                if (score > best) { best = score; pick = def; }
            }
            if (pick == null) return;
            // 몸 그림: 자식 그림 가운데 가장 큰 것 (그림자나 작은 표시가 아니라 몸을 고르려고)
            SpriteRenderer target = null;
            float tallest = 0f;
            foreach (var sr in enemy.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr == null || sr.sprite == null || !sr.enabled) continue;
                float h = sr.sprite.bounds.size.y;
                if (h > tallest) { tallest = h; target = sr; }
            }
            if (target == null) return;
            var frames = Frames(pick, target.sprite);
            if (frames == null) return;
            var animator = enemy.GetComponent<EnemySpriteAnimator>();
            if (animator != null) animator.enabled = false;
            var driver = enemy.gameObject.AddComponent<FreeSkinDriver_TEMP>();
            driver.Setup(enemy, target, frames, pick.Order.IndexOf('L') < 0);
            skinned++;
            if (skinned <= 20) Debug.Log($"[FreeAssets_TEMP] {map}맵 {name} → {pick.Sheet}");
        }

        /// <summary>그림을 칸으로 잘라 방향(아래·위·왼쪽·오른쪽)마다 프레임 줄을 만든다. 크기는 원래 몹 그림의 키에 맞춘다.</summary>
        Sprite[][] Frames(SkinDef def, Sprite original)
        {
            float height = Mathf.Max(0.2f, original.bounds.size.y * def.Scale);
            string key = $"{def.Sheet}|{def.CellW}|{def.CellH}|{def.Axis}|{def.Order}|{def.Frames}|{def.Start}|{height:0.00}";
            if (sheetCache.TryGetValue(key, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(Root + def.Sheet);
            if (tex == null)
            {
                Debug.LogWarning($"[FreeAssets_TEMP] 그림이 없다: {def.Sheet}");
                sheetCache[key] = null;
                return null;
            }
            tex.filterMode = FilterMode.Point;
            int cols = Mathf.Max(1, tex.width / def.CellW), rows = Mathf.Max(1, tex.height / def.CellH);
            float ppu = def.CellH / height;
            var result = new Sprite[4][];
            const string Dirs = "DULR";
            for (int d = 0; d < 4; d++)
            {
                int index = def.Axis == "none" ? 0 : def.Order.IndexOf(Dirs[d]);
                if (index < 0) index = Dirs[d] == 'L' ? def.Order.IndexOf('R') : 0; // 왼쪽 그림이 없으면 오른쪽을 뒤집어 쓴다
                if (index < 0) index = 0;
                var list = new List<Sprite>();
                for (int f = 0; f < def.Frames; f++)
                {
                    int col, row;
                    if (def.Axis == "cols") { col = index; row = def.Start + f; }
                    else if (def.Axis == "rows") { col = def.Start + f; row = index; }
                    else { col = f; row = def.Start; }
                    if (col >= cols || row >= rows) break;
                    var rect = new Rect(col * def.CellW, tex.height - (row + 1) * def.CellH, def.CellW, def.CellH);
                    list.Add(Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect));
                }
                result[d] = list.ToArray();
            }
            if (result[0].Length == 0) result = null;
            sheetCache[key] = result;
            return result;
        }

        // ---- 소리 ----

        void Play(string name, float minGap = 0.05f)
        {
            if (!sounds.TryGetValue(name, out var s) || Time.unscaledTime - s.LastAt < minGap) return;
            s.LastAt = Time.unscaledTime;
            sfxSource.PlayOneShot(s.Clip, s.Volume);
        }

        void UpdateMusic()
        {
            var run = RunDirector.Instance;
            string want = "";
            if (run != null && run.CurrentPhase != RunDirector.Phase.Idle)
            {
                var room = Room.Current;
                bool bossFight = room != null && room.CurrentState == Room.State.Fighting && run.CurrentNode == NodeType.Boss;
                want = bossFight && music.ContainsKey("boss") ? "boss" : "run";
            }
            if (want == musicState) return;
            musicState = want;
            if (want.Length == 0 || !music.TryGetValue(want, out var m))
            {
                musicSource.Stop();
                return;
            }
            musicSource.clip = m.Clip;
            musicSource.volume = m.Volume;
            musicSource.Play();
        }

        void HookPlayer(PlayerMotor motor)
        {
            if (motor == hookedMotor) return;
            if (hookedMotor != null)
            {
                hookedMotor.ActionPlayed -= OnAction;
                hookedMotor.Dashed -= OnDashed;
            }
            if (hookedHealth != null)
            {
                hookedHealth.Hurt -= OnHurt;
                hookedHealth.Downed -= OnDowned;
                hookedHealth.Revived -= OnRevived;
            }
            if (hookedInventory != null) hookedInventory.Acquired -= OnAcquired;
            if (hookedForm != null) hookedForm.FormChanged -= OnFormChanged;
            hookedMotor = motor;
            hookedHealth = motor != null ? motor.GetComponent<PlayerHealth>() : null;
            hookedInventory = motor != null ? motor.GetComponent<PlayerInventory>() : null;
            hookedForm = motor != null ? motor.GetComponent<PlayerForm>() : null;
            if (hookedMotor != null)
            {
                hookedMotor.ActionPlayed += OnAction;
                hookedMotor.Dashed += OnDashed;
            }
            if (hookedHealth != null)
            {
                hookedHealth.Hurt += OnHurt;
                hookedHealth.Downed += OnDowned;
                hookedHealth.Revived += OnRevived;
            }
            if (hookedInventory != null) hookedInventory.Acquired += OnAcquired;
            if (hookedForm != null) hookedForm.FormChanged += OnFormChanged;
        }

        void HookRoom(Room room)
        {
            if (room == hookedRoom) return;
            if (hookedRoom != null)
            {
                hookedRoom.Cleared -= OnRoomCleared;
                hookedRoom.FightStarted -= OnFightStarted;
            }
            hookedRoom = room;
            if (hookedRoom != null)
            {
                hookedRoom.Cleared += OnRoomCleared;
                hookedRoom.FightStarted += OnFightStarted;
            }
        }

        void OnAction(PlayerAction action, Vector2 dir, float duration)
        {
            switch (action)
            {
                case PlayerAction.Attack: Play("attack"); break;
                case PlayerAction.Heavy: Play("heavy"); break;
                case PlayerAction.SkillQ:
                case PlayerAction.SkillE: Play("skill"); break;
                case PlayerAction.Ult: Play("ult"); break;
            }
        }

        void OnDashed(Vector2 dir) => Play("dash");
        void OnHurt(float amount) => Play("hurt", 0.15f);
        void OnDowned() => Play("down");
        void OnRevived() => Play("revive");
        void OnAcquired(ItemData item) => Play("item");
        void OnFormChanged(CharacterForm previous, CharacterForm current) { if (previous != null && current != null && current.tier > previous.tier) Play("evolve"); }
        void OnEnemyDamaged(Enemy enemy) => Play("enemy_hit", 0.06f);
        void OnEnemyDied(Enemy enemy) => Play("enemy_die", 0.06f);
        void OnFightStarted(Room room) => Play("fight_start");
        void OnRoomCleared(Room room) { if (room != null && room.WaveCount > 0) Play("room_clear"); }
        void OnFloorCleared(RunDirector run) => Play("map_clear");
        void OnRunCleared(RunDirector run) => Play("map_clear");
        void OnSettled(RunResult result) => Play("result");

        void OnCurrencyChanged()
        {
            if (RunCurrency.Amount > lastCurrency) Play("coin", 0.08f);
            lastCurrency = RunCurrency.Amount;
        }
    }

    /// <summary>TEMP: 몹 한 마리의 그림을 무료 에셋 프레임으로 돌린다 (원래 몹 애니메이터는 꺼 둔다).</summary>
    public class FreeSkinDriver_TEMP : MonoBehaviour
    {
        const float Fps = 7f;

        Enemy enemy;
        SpriteRenderer target;
        Sprite[][] frames;
        bool flipForLeft;
        Vector2 lastPos;
        int dir;
        float time;

        public void Setup(Enemy enemy, SpriteRenderer target, Sprite[][] frames, bool flipForLeft)
        {
            this.enemy = enemy;
            this.target = target;
            this.frames = frames;
            this.flipForLeft = flipForLeft;
            lastPos = transform.position;
        }

        void LateUpdate()
        {
            if (enemy == null || target == null || frames == null) return;
            Vector2 pos = transform.position;
            Vector2 delta = pos - lastPos;
            lastPos = pos;
            bool moving = delta.sqrMagnitude > 0.0000005f;
            Vector2 face = moving ? delta : enemy.DirectionToNearestPlayer();
            if (!enemy.IsDead && face.sqrMagnitude > 0.0001f)
                dir = Mathf.Abs(face.x) > Mathf.Abs(face.y) ? (face.x < 0f ? 2 : 3) : (face.y < 0f ? 0 : 1);
            // 가만히 있을 때도 천천히 움직여 보이게 한다 (무료 그림에는 대기 동작이 따로 없다)
            if (!enemy.IsDead) time += Time.deltaTime * (moving ? 1f : 0.4f);
            var row = frames[dir];
            if (row == null || row.Length == 0) row = frames[0];
            target.sprite = row[Mathf.FloorToInt(time * Fps) % row.Length];
            target.flipX = flipForLeft && dir == 2;
        }
    }
}
