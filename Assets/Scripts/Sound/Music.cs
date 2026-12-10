using System.Collections.Generic;
using AstralKin.GameUI;
using AstralKin.Map;
using AstralKin.Meta;
using AstralKin.Rooms;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AstralKin.Sound
{
    /// <summary>
    /// 배경 음악을 지금 있는 곳에 맞춰 튼다. 게임이 켜지면 저절로 하나 생겨서 씬이 바뀌어도 남는다.
    /// - 곡 파일은 Assets/Audio/BGM/Resources/Bgm/bgm_이름.mp3 에서 처음 쓸 때 읽는다. 파일이 없으면 조용히 넘어간다 (경고는 이름마다 한 번).
    /// - 어디서 어느 곡을 트는지 (12/9 NK가 넣은 곡 14개, 파일 이름 그대로):
    ///   타이틀 씬 = title, 마을(판 밖) = hub, 1~5맵 = map1~map5, 블랙홀(6맵) = map6,
    ///   보스 방에서 싸우는 동안 = 그 맵의 _boss 곡, 대기방 = 방금 깬 맵의 곡 (1맵 다음 대기방은 map1, 12/9 NK), 결과 화면 = hub (결과 창은 마을 위에 뜬다).
    /// - 곡이 바뀔 때는 앞 곡을 줄이면서 새 곡을 키운다 (교차). 일시정지·시간 멈춤에도 그대로 흐른다.
    /// - 크기는 "곡마다 정한 크기 × 옵션의 배경음 크기"다 (전체 음량은 AudioListener.volume이 따로 곱한다). 옵션을 바꾸면 바로 따른다.
    /// - 판 상태(맵 번호·대기방·보스 싸움)는 네트워크로 모든 PC에 같으니, PC마다 스스로 골라 튼다.
    /// 곡을 바꾸려면 같은 이름의 파일로 덮어쓴다. 시험 창(F4)에서 곡을 하나씩 골라 들어 볼 수 있다 (Preview).
    /// TEMP (12/9 NK): 어디서 어느 곡을 틀지, 곡마다 크기, 교차 시간은 기획서에 없어서 임시로 정했다. 결과 화면 전용 곡은 없어서 마을 곡을 쓴다.
    /// </summary>
    public class Music : MonoBehaviour
    {
        /// <summary>Resources 아래 곡 폴더.</summary>
        public const string Root = "Bgm/";
        /// <summary>타이틀 씬 이름.</summary>
        const string TitleScene = "Title";
        /// <summary>교차하는 시간 (초). TEMP</summary>
        const float FadeSeconds = 1.2f;

        struct Def
        {
            public string Label;
            public float Volume;
            public Def(string label, float volume) { Label = label; Volume = volume; }
        }

        // TEMP: 이름 → (언제 나오는 곡인지, 크기). 파일 이름은 bgm_이름.
        static readonly Dictionary<string, Def> defs = new Dictionary<string, Def>
        {
            { "title", new Def("타이틀 화면", 0.6f) },
            { "hub", new Def("마을 · 결과 화면", 0.6f) },
            { "map1", new Def("1맵", 0.6f) },
            { "map1_boss", new Def("1맵 보스", 0.6f) },
            { "map2", new Def("2맵", 0.6f) },
            { "map2_boss", new Def("2맵 보스", 0.6f) },
            { "map3", new Def("3맵", 0.6f) },
            { "map3_boss", new Def("3맵 보스", 0.6f) },
            { "map4", new Def("4맵", 0.6f) },
            { "map4_boss", new Def("4맵 보스", 0.6f) },
            { "map5", new Def("5맵", 0.6f) },
            { "map5_boss", new Def("5맵 보스", 0.6f) },
            { "map6", new Def("블랙홀 (6맵)", 0.6f) },
            { "map6_boss", new Def("블랙홀 보스", 0.6f) },
        };

        static Music instance;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        // 두 채널을 번갈아 쓴다: 지금 곡(front)과 줄어드는 앞 곡(back)
        AudioSource front, back;
        string playing = "";
        float frontFade = 1f, backFade;

        /// <summary>표에 있는 곡 이름 전부 (시험·점검용).</summary>
        public static IEnumerable<string> Names => defs.Keys;

        /// <summary>그 곡이 언제 나오는지 (시험 화면에 보여 줄 설명).</summary>
        public static string LabelOf(string name) => defs.TryGetValue(name, out var d) ? d.Label : "";

        /// <summary>그 이름의 곡 파일이 있는지.</summary>
        public static bool Has(string name) => Clip(name) != null;

        /// <summary>시험용: 이 곡만 튼다 (null이면 다시 있는 곳에 맞춰 고른다).</summary>
        public static string Preview { get; set; }

        /// <summary>지금 트는 곡 이름 (없으면 빈 글).</summary>
        public static string Playing => instance != null ? instance.playing : "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Music>();
        }

        void Awake()
        {
            front = NewSource();
            back = NewSource();
        }

        AudioSource NewSource()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = true;
            s.spatialBlend = 0f;
            s.priority = 0; // 효과음이 많아도 음악이 끊기지 않게
            return s;
        }

        void Update()
        {
            string want = Preview ?? Choose();
            if (want != playing) Switch(want);

            // 교차: 새 곡은 키우고 앞 곡은 줄인다 (시간 멈춤에도 흐르게 unscaled)
            float step = Time.unscaledDeltaTime / FadeSeconds;
            frontFade = Mathf.MoveTowards(frontFade, 1f, step);
            backFade = Mathf.MoveTowards(backFade, 0f, step);
            if (back.isPlaying && backFade <= 0f) back.Stop();

            float option = GameSettings.MusicVolume;
            front.volume = VolumeOf(playing) * frontFade * option;
            back.volume = VolumeOf(back.clip != null ? back.clip.name : "") * backFade * option;
        }

        /// <summary>지금 있는 곳에 맞는 곡 이름. 빈 글이면 음악을 끈다.</summary>
        static string Choose()
        {
            if (SceneManager.GetActiveScene().name == TitleScene) return "title";
            var run = RunDirector.Instance;
            if (run == null || run.CurrentPhase == RunDirector.Phase.Idle) return "hub";
            // 대기방에서는 Floor가 방금 깬 맵 그대로라서 그 맵 곡이 이어진다 (보스 방이 없으니 보스 곡은 안 나온다)
            int map = Mathf.Clamp(run.Floor, 1, FloorLayout.LastFloor);
            var room = Room.Current;
            bool bossFight = room != null && room.CurrentState == Room.State.Fighting && run.CurrentNode == NodeType.Boss;
            string name = bossFight ? $"map{map}_boss" : $"map{map}";
            // 보스 곡이 없으면 그 맵 곡을 계속 튼다
            return Has(name) ? name : $"map{map}";
        }

        void Switch(string want)
        {
            playing = want;
            var clip = string.IsNullOrEmpty(want) ? null : Clip(want);
            if (front.clip == clip && front.isPlaying) return;
            // 지금 곡을 뒤 채널로 넘겨 줄이고, 앞 채널에서 새 곡을 처음부터 키운다
            (front, back) = (back, front);
            backFade = frontFade;
            frontFade = 0f;
            front.Stop();
            front.clip = clip;
            if (clip != null) front.Play();
        }

        static float VolumeOf(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0f;
            if (name.StartsWith("bgm_")) name = name.Substring(4);
            return defs.TryGetValue(name, out var d) ? d.Volume : 0.6f;
        }

        static AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(Root + "bgm_" + name);
            if (clip == null) Debug.LogWarning($"[Music] 곡 파일이 없다: {Root}bgm_{name}");
            clips[name] = clip;
            return clip;
        }
    }
}
