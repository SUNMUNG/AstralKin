using System.Collections.Generic;
using AstralKin.GameUI;
using UnityEngine;

namespace AstralKin.Sound
{
    /// <summary>
    /// 효과음을 이름으로 튼다: <c>Sfx.Play("chest_open")</c>. 게임 어디에서나 부를 수 있다.
    /// - 소리 파일은 Resources/Sfx_TEMP/sfx_이름_TEMP 에서 처음 쓸 때 읽는다. 파일이 없으면 조용히 넘어간다 (경고는 이름마다 한 번).
    /// - 크기는 "소리마다 정한 크기 × 옵션의 효과음 크기"다 (전체 음량은 AudioListener.volume이 따로 곱한다).
    /// - 같은 소리가 한꺼번에 겹치지 않게 소리마다 최소 간격이 있고, 자주 나는 소리는 높낮이를 조금씩 흔든다.
    /// 언제 어떤 소리를 트는지는 SfxHooks가 게임 이벤트를 듣고 정한다.
    /// TEMP (12/12 NK): 소리 파일은 모두 CC0 무료 소리에서 고른 임시 소리이고 (출처: Assets/Audio/SFX/CREDITS_TEMP.md), 크기·간격·높낮이 값은 기획서에 없어서 임시값이다. 최종 소리는 SH 담당.
    /// </summary>
    public static class Sfx
    {
        /// <summary>Resources 아래 소리 폴더.</summary>
        public const string Root = "Sfx_TEMP/";
        const int Voices = 12;

        struct Def
        {
            public string Label;
            public float Volume, MinGap, Pitch;
            public Def(string label, float volume, float minGap = 0.05f, float pitch = 0f) { Label = label; Volume = volume; MinGap = minGap; Pitch = pitch; }
        }

        // TEMP: 이름 → (언제 나는 소리인지, 크기, 같은 소리 최소 간격(초), 높낮이 흔들기 ±). 여기에 없는 이름도 틀 수 있다 (기본값).
        static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>
        {
            // 전투: 플레이어
            { "attack", new Def("기본 공격", 0.5f, 0.05f, 0.08f) },
            { "heavy", new Def("강공격", 0.65f) },
            { "charge_start", new Def("강공격 모으기 시작", 0.4f, 0.2f) },
            { "charge_full", new Def("강공격 가득 모임", 0.5f, 0.2f) },
            { "skill_q", new Def("Q 검기", 0.55f) },
            { "skill_heal", new Def("E 회복", 0.55f) },
            { "skill_dash", new Def("E 돌진 베기", 0.55f) },
            { "ult", new Def("R 사용", 0.7f, 0.3f) },
            { "ult_ready", new Def("R 게이지 가득", 0.5f, 1f) },
            { "dash", new Def("대시", 0.4f, 0.05f, 0.06f) },
            { "hurt", new Def("피격", 0.6f, 0.15f, 0.05f) },
            { "down", new Def("쓰러짐", 0.7f, 0.5f) },
            { "revive", new Def("일어남", 0.65f, 0.5f) },
            { "stardust_short", new Def("별가루 부족", 0.4f, 0.25f) },
            // 전투: 적·방
            { "enemy_hit", new Def("적 피격", 0.35f, 0.06f, 0.1f) },
            { "enemy_die", new Def("적 처치", 0.45f, 0.06f, 0.1f) },
            { "boss_appear", new Def("보스 싸움 시작", 0.7f, 1f) },
            { "boss_die", new Def("보스 처치", 0.8f, 1f) },
            { "fight_start", new Def("싸움 시작", 0.45f, 0.5f) },
            { "room_clear", new Def("방 클리어", 0.6f, 0.5f) },
            { "map_clear", new Def("맵 클리어", 0.7f, 1f) },
            { "run_clear", new Def("판 클리어", 0.75f, 1f) },
            { "game_over", new Def("전멸", 0.7f, 1f) },
            { "result", new Def("결과 화면", 0.6f, 1f) },
            // 줍기·아이템
            { "coin", new Def("재화 줍기", 0.3f, 0.07f, 0.12f) },
            { "item_get", new Def("아이템 얻음", 0.55f, 0.1f) },
            { "item_get_high", new Def("전설·신화·진화의 돌 얻음", 0.65f, 0.1f) },
            { "consumable_use", new Def("소모품 사용", 0.55f, 0.1f) },
            { "deny", new Def("안 됨 (재화 부족 등)", 0.4f, 0.2f) },
            { "evolve", new Def("진화", 0.75f, 0.5f) },
            // 상호작용
            { "interact", new Def("F로 쓰기 (마을 시설, 봉인된 벽)", 0.45f, 0.1f) },
            { "chest_open", new Def("상자 열림", 0.6f, 0.1f) },
            { "cards_show", new Def("고르기 카드 뜸", 0.5f, 0.2f) },
            { "card_pick", new Def("카드 고름", 0.55f, 0.2f) },
            { "door_pass", new Def("다음 방으로", 0.4f, 0.2f) },
            { "portal_open", new Def("포털 열림", 0.6f, 0.5f) },
            { "warp", new Def("포털 이동 (판 시작, 다음 맵)", 0.65f, 0.5f) },
            { "wall_hit", new Def("금 간 벽 때림", 0.5f, 0.06f, 0.08f) },
            { "wall_break", new Def("금 간 벽 부서짐", 0.7f, 0.5f) },
            { "seal_open", new Def("봉인된 벽 열림", 0.7f, 0.5f) },
            { "ping", new Def("핑", 0.45f, 0.1f) },
            // 상점
            { "shop_open", new Def("상점 열기", 0.5f, 0.3f) },
            { "buy", new Def("사기 (재화 씀)", 0.55f, 0.08f) },
            { "slot_spin", new Def("슬롯머신 도는 중", 0.5f, 0.3f) },
            { "slot_stop", new Def("슬롯머신 멈춤", 0.6f, 0.2f) },
            // 인벤토리·영구 성장
            { "inv_place", new Def("궤도에 넣기", 0.45f, 0.05f, 0.05f) },
            { "inv_remove", new Def("궤도에서 빼기", 0.45f, 0.05f) },
            { "inv_rotate", new Def("고리 돌리기", 0.4f, 0.04f, 0.06f) },
            { "spoke_lock", new Def("줄기 잠금", 0.5f, 0.1f) },
            { "synergy_on", new Def("시너지 켜짐", 0.6f, 0.3f) },
            { "meta_buy", new Def("별빛으로 구매", 0.6f, 0.1f) },
            // 화면
            { "ui_hover", new Def("버튼 위에 올림", 0.2f, 0.04f, 0.04f) },
            { "ui_click", new Def("버튼 누름", 0.4f, 0.04f) },
            { "ui_open", new Def("창 열기", 0.4f, 0.1f) },
            { "ui_close", new Def("창 닫기", 0.35f, 0.1f) },
        };

        static readonly Def Fallback = new Def("", 0.5f);
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float> lastAt = new Dictionary<string, float>();
        static AudioSource[] voices;
        static int next;

        /// <summary>
        /// 플레이를 누를 때마다 읽어 둔 소리를 비운다. 이 프로젝트는 플레이할 때 스크립트를 다시 읽지 않아서(Domain Reload 끔)
        /// 안 비우면 소리 파일을 바꿔도 에디터를 다시 켤 때까지 예전에 읽은 소리가 남을 수 있다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            clips.Clear();
            lastAt.Clear();
            voices = null;
            next = 0;
        }

        /// <summary>이 표에 있는 소리 이름 전부 (시험·점검용).</summary>
        public static IEnumerable<string> Names => defs.Keys;

        /// <summary>그 소리가 언제 나는지 (시험 화면에 보여 줄 설명).</summary>
        public static string LabelOf(string name) => defs.TryGetValue(name, out var d) ? d.Label : "";

        /// <summary>이름으로 효과음을 한 번 튼다. volumeScale은 이 한 번만 곱하는 크기 (기본 1).</summary>
        public static void Play(string name, float volumeScale = 1f)
        {
            if (string.IsNullOrEmpty(name) || !Application.isPlaying) return;
            var def = defs.TryGetValue(name, out var d) ? d : Fallback;
            float now = Time.unscaledTime;
            if (lastAt.TryGetValue(name, out float last) && now - last < def.MinGap && now >= last) return;
            var clip = Clip(name);
            if (clip == null) return;
            float volume = def.Volume * volumeScale * GameSettings.SfxVolume;
            if (volume <= 0.001f) return;
            lastAt[name] = now;
            var voice = NextVoice();
            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume);
            voice.pitch = def.Pitch > 0f ? 1f + Random.Range(-def.Pitch, def.Pitch) : 1f;
            voice.Play();
        }

        /// <summary>그 이름의 소리 파일이 있는지.</summary>
        public static bool Has(string name) => Clip(name) != null;

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(Root + "sfx_" + name + "_TEMP");
            if (clip == null) Debug.LogWarning($"[Sfx] 소리 파일이 없다: {Root}sfx_{name}_TEMP");
            clips[name] = clip;
            return clip;
        }

        static AudioSource NextVoice()
        {
            if (voices == null || voices[0] == null)
            {
                var go = new GameObject("Sfx");
                Object.DontDestroyOnLoad(go);
                voices = new AudioSource[Voices];
                for (int i = 0; i < Voices; i++)
                {
                    var s = go.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.spatialBlend = 0f;
                    voices[i] = s;
                }
            }
            // 쉬고 있는 채널을 먼저 쓰고, 다 쓰는 중이면 가장 오래된 차례를 덮어쓴다.
            for (int i = 0; i < Voices; i++)
            {
                var s = voices[(next + i) % Voices];
                if (s.isPlaying) continue;
                next = (next + i + 1) % Voices;
                return s;
            }
            var oldest = voices[next];
            next = (next + 1) % Voices;
            return oldest;
        }
    }
}
