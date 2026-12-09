using System;
using System.Collections.Generic;
using System.Globalization;
using AstralKin.Enemies;
using AstralKin.GameUI;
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
    /// TEMP: 임시 무료 소리(CC0)를 게임에 입힌다 (테스트 기획 구현 6단계). 12/8 SH: 무료 그림(2맵부터 몹 겉모습)은 지웠다. 출처와 라이선스는 같은 폴더의 CREDITS_TEMP.md.
    /// - 소리: 공격, 피격, 처치, 방 클리어, 재화, 아이템, 진화, 맵 클리어 효과음과 배경 음악.
    /// 무엇을 어디에 쓸지는 Resources/Free_TEMP/skins_TEMP.txt에 적는다. 파일이 없거나 그림·소리가 없으면 아무 일도 하지 않는다.
    ///
    /// skins_TEMP.txt 한 줄 형식 (#으로 시작하면 주석, 칸은 빈칸으로 나눈다. 경로는 Resources/Free_TEMP/ 아래, 확장자 없이):
    ///   sfx   이벤트  소리  음량
    ///   music 상태(run|boss)  소리  음량
    /// 최종 소리가 나오면 이 폴더째 지운다.
    /// 12/9 NK: 효과음은 PixelLab으로 만든 소리로 바꾸고 Assets/Scripts/Sound(Sfx, SfxHooks)가 튼다. skins_TEMP.txt에서 sfx 줄을 뺐으므로 여기 효과음 코드는 아무 소리도 내지 않고, 배경 음악만 튼다.
    /// </summary>
    public class FreeAssets_TEMP : MonoBehaviour
    {
        const string Root = "Free_TEMP/";

        class Sound
        {
            public AudioClip Clip;
            public float Volume;
            public float LastAt = -10f;
        }

        static FreeAssets_TEMP instance;

        readonly Dictionary<string, Sound> sounds = new Dictionary<string, Sound>();
        readonly Dictionary<string, Sound> music = new Dictionary<string, Sound>();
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
            Debug.Log($"[FreeAssets_TEMP] 효과음 {sounds.Count}개, 음악 {music.Count}개");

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
            }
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
            if (want == musicState)
            {
                // 옵션의 배경음 크기를 바로 따른다 (12/9 NK)
                if (want.Length > 0 && music.TryGetValue(want, out var playing)) musicSource.volume = playing.Volume * GameSettings.MusicVolume;
                return;
            }
            musicState = want;
            if (want.Length == 0 || !music.TryGetValue(want, out var m))
            {
                musicSource.Stop();
                return;
            }
            musicSource.clip = m.Clip;
            musicSource.volume = m.Volume * GameSettings.MusicVolume;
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
}
