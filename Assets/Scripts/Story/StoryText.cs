using System.Collections.Generic;

namespace AstralKin.Story
{
    /// <summary>컷신 배경 그림 (StoryArt에 든 PixelLab 그림 6장).</summary>
    public enum StoryBg { None, VillageNight, BlackHoleSky, Starfall, Observatory, BlackHoleHeart, VillageDawn }

    /// <summary>글 한 토막. Speaker가 비어 있으면 해설이다. Cue는 이 글이 나올 때 그림 위에서 일어나는 연출 이름 (StoryStage.cs의 RunCue).</summary>
    public class Beat
    {
        public string Speaker;
        public string Text;
        public string Cue;

        public Beat(string text, string cue = null) { Text = text; Cue = cue; }
        public Beat(string speaker, string text, string cue) { Speaker = speaker; Text = text; Cue = cue; }
    }

    /// <summary>그림 한 장과 그 위에서 읽는 글들. Setup은 그림이 뜰 때 한 번 일어나는 일.</summary>
    public class Scene
    {
        public StoryBg Bg;
        public string Setup;
        public Beat[] Beats;

        public Scene(StoryBg bg, string setup, params Beat[] beats) { Bg = bg; Setup = setup; Beats = beats; }
    }

    public class Cutscene
    {
        public string Id;
        public Scene[] Scenes;

        public Cutscene(string id, params Scene[] scenes) { Id = id; Scenes = scenes; }
    }

    /// <summary>
    /// 이야기 글 전부 (12/12 NK: 스토리 초안 3안 '끝나지 않는 밤'을 게임에 넣기).
    /// 줄거리: 별씨 마을은 같은 밤을 되풀이한다. 밤을 붙잡고 있는 사람은 관측소의 현자이고,
    /// 블랙홀의 '별을 삼킨 자'는 현자가 지키지 못한 첫 번째 별의 아이다. 승천 5단계로 블랙홀을 깨면 밤이 풀리고 아침이 온다.
    /// TEMP: 문장은 모두 초안이다 (기획서에 없는 글). 이름을 새로 지은 것은 없다 (현자, 별의 아이, 맵·보스 이름은 이미 있던 것).
    /// 영어는 아직 없다 (Loc 표에 넣지 않았다).
    /// </summary>
    public static class StoryText
    {
        public const string Sage = "현자";
        public const string Swallower = "별을 삼킨 자";
        public const string FirstChild = "첫 번째 별의 아이";

        public const string IntroId = "intro";
        public const string EndingId = "ending";
        public const string TrueEndingId = "true_ending";

        // ---- 컷신 ----

        public static readonly Cutscene Intro = new Cutscene(IntroId,
            new Scene(StoryBg.VillageNight, "twinkle",
                new Beat("별씨 마을은 밤하늘의 별빛으로 사는 마을이다."),
                new Beat("밭도, 등불도, 사람들의 꿈도 별빛을 먹고 자란다.")),
            new Scene(StoryBg.BlackHoleSky, "swallow",
                new Beat("어느 밤, 하늘 한가운데가 열렸다."),
                new Beat("블랙홀은 별을 하나씩 삼키기 시작했다."),
                new Beat("삼켜지기 직전, 별 하나가 마을 밖 들판으로 떨어졌다.", "meteor")),
            new Scene(StoryBg.Starfall, "crater_glow",
                new Beat("별이 떨어진 자리는 한참을 식지 않고 빛났다."),
                new Beat("그리고 별 조각은 아이의 모습으로 깨어났다.", "child_wake")),
            new Scene(StoryBg.Observatory, "sage_meets_child",
                new Beat(Sage, "깨어났구나, 별의 아이야.", null),
                new Beat(Sage, "하늘의 별이 사라지고 있다. 포털을 지나 저 블랙홀까지 내려가, 별을 되찾아 다오.", null),
                new Beat(Sage, "…아침이 오기 전에.", "sage_look_up"),
                new Beat("그날부터 별의 아이는 블랙홀로 내려갔다."),
                new Beat("그런데 이상하게도, 이 마을의 밤은 끝나지 않았다.", "lights_dim")));

        public static readonly Cutscene Ending = new Cutscene(EndingId,
            new Scene(StoryBg.BlackHoleSky, "hole_fades",
                new Beat("별을 삼킨 자가 쓰러지자 블랙홀이 걷혔다."),
                new Beat("삼켜졌던 별 몇 개가 하늘로 돌아갔다.", "stars_return")),
            new Scene(StoryBg.VillageNight, "twinkle",
                new Beat("별의 아이는 마을로 돌아왔다."),
                new Beat("그런데 아침이 오지 않았다."),
                new Beat("등불도, 주민들의 인사도, 분수의 물소리도 떠나던 밤 그대로였다.")),
            new Scene(StoryBg.Observatory, "sage_meets_child",
                new Beat(Sage, "…돌아왔구나.", null),
                new Beat("현자는 처음으로 눈을 피했다.", "sage_turn_away"),
                new Beat(Sage, "블랙홀은 다시 자랄 게다. 더 깊은 밤이 너를 기다린다.", null),
                new Beat("승천이 열렸다.", "ribbon:엔딩")));

        public static readonly Cutscene TrueEnding = new Cutscene(TrueEndingId,
            new Scene(StoryBg.BlackHoleHeart, "dark_child",
                new Beat("다섯 번째 깊은 밤의 끝."),
                new Beat("별을 삼킨 자의 검은 껍질이 부서지고, 그 안에서 한 아이가 고개를 들었다.", "dark_child_reveal"),
                new Beat("아주 오래전 이 밤에 갇힌, 첫 번째 별의 아이였다."),
                new Beat(FirstChild, "…할아버지는, 아직도 하늘을 보고 있어?", null)),
            new Scene(StoryBg.Observatory, "sage_meets_child",
                new Beat("별의 아이는 현자에게 물었다. 이제 놓아주어도 되겠느냐고."),
                new Beat(Sage, "아침이 오면 그 아이는 떠난다. 나는 그게 두려워 밤을 묶어 두었다.", null),
                new Beat(Sage, "그 밤 속에서 그 아이가 혼자 별을 삼키고 있었는데도.", "sage_look_up"),
                new Beat(Sage, "…그래. 이제 보내 주자.", null),
                new Beat("현자가 망원경을 멈추자 관측소의 불이 꺼졌다.", "lights_dim")),
            new Scene(StoryBg.VillageNight, "twinkle",
                new Beat("첫 번째 별의 아이는 빛이 되어 하늘로 돌아갔다.", "star_rise"),
                new Beat("마을 하늘에 별이 모두 돌아왔다.", "stars_return"),
                new Beat("그리고 별씨 마을에, 처음으로 아침이 왔다.", "dawn"),
                new Beat(Sage, "좋은 아침이구나, 별의 아이야.", "ribbon:진짜 엔딩")));

        public static Cutscene Find(string id) =>
            id == IntroId ? Intro : id == EndingId ? Ending : id == TrueEndingId ? TrueEnding : null;

        // ---- 현자 대화 (마을 관측소 옆, 진행에 따라 바뀐다) ----

        /// <summary>현자 대화의 단계 (0 = 첫 판 전 … 7 = 진짜 엔딩 뒤). runs = 끝낸 판 수, clears = 블랙홀을 깬 횟수.</summary>
        public static int SageStage(int runs, int clears, bool sawTrueEnding)
        {
            if (sawTrueEnding) return 7;
            if (clears >= 5) return 6;
            if (clears >= 1) return 1 + clears; // 2~5
            return runs > 0 ? 1 : 0;
        }

        /// <summary>그 단계에서 처음 말을 걸면 듣는 이야기.</summary>
        public static readonly string[][] SageTalk =
        {
            new[]
            {
                "출발 포털은 광장 동쪽에 있다. 포털을 지나면 별가루 숲이야.",
                "쓰러져도 걱정 마라. 너는 별 조각으로 돌아가 이 마을에서 다시 깨어난다.",
                "…그게 다행인지는, 나도 모르겠다만.",
            },
            new[]
            {
                "돌아왔구나. 다친 데는 없고?",
                "이상하지. 네가 얼마나 오래 싸우다 왔든, 돌아오면 늘 같은 밤이다.",
                "마을 사람들은 모른다. 기억하는 건 너와, 네가 가져온 별빛뿐이야.",
                "별빛은 기억이다. 별빛 나무에 주면 다음의 너는 조금 더 강해지지.",
            },
            new[]
            {
                "…블랙홀을 걷어 냈다고.",
                "그런데도 아침은 오지 않았지. 왜인지는… 아직 말할 수 없구나.",
                "포털 옆의 검은 별을 봤느냐. 승천이다. 더 깊은 밤으로 들어가는 문이야.",
                "거기서는 지난 밤에 잃은 별들이 암흑성이 되어 네 궤도에 달라붙을 게다.",
            },
            new[]
            {
                "또 깼구나. 이번이 몇 번째 밤인지, 나는 이제 세지 않는다.",
                "성운 바다에서 본 것들을 너무 믿지 마라. 지난 밤들이 흐려져 고인 곳이니.",
            },
            new[]
            {
                "고리 잔해 지대의 대관측기를 봤겠지.",
                "그건 내 망원경이었다. 아주 오래전, 내가 처음으로 하늘을 지키려 했을 때의.",
                "무엇을 지키려 했는지는… 네가 더 깊이 내려가면 알게 될 게다.",
            },
            new[]
            {
                "네가 블랙홀을 깰 때마다 하늘이 조금씩 밝아진다. 사람들은 좋아하더구나.",
                "나는 솔직히 두렵다. 아침이 가까워지는 것이.",
            },
            new[]
            {
                "별을 삼킨 자가 네 흉내를 내더냐. 네가 만난 것들을, 네 칼끝을.",
                "그 아이는 다 기억한다. 이번 밤만이 아니라 지나간 모든 밤을.",
                "…그래. 내가 지키지 못한 첫 번째 별의 아이다.",
                "아침이 오면 그 아이는 영영 떠난다. 그래서 나는 밤을 묶어 두었다.",
                "승천 5단계의 밤 끝에서 그 아이를 만나거든 내 대신 물어 다오. 이제 놓아주어도 되겠느냐고.",
            },
            new[]
            {
                "좋은 아침이구나. 이 말을 다시 하게 될 줄은 몰랐다.",
                "저 하늘의 새 별이 보이느냐. 네 덕에 제자리로 돌아간 아이다.",
                "블랙홀은 또 자랄 게다. 하지만 이제는 밤이 끝나면 아침이 온다. 그거면 됐다.",
            },
        };

        /// <summary>그 단계의 이야기를 이미 들었으면 말을 걸 때마다 번갈아 나오는 한마디.</summary>
        public static readonly string[][] SageIdle =
        {
            new[] { "포털은 광장 동쪽이다. 조심해서 다녀오너라." },
            new[] { "별빛은 기억이다. 잊지 않게 나무에 맡겨 두어라.", "오늘 밤도… 그래, 같은 밤이구나." },
            new[] { "더 깊은 밤은 포털 옆 검은 별에서 고른다.", "아침은… 아직 멀었다." },
            new[] { "성운 바다의 신기루를 조심해라.", "몇 번째 밤인지 세지 마라. 나처럼 된다." },
            new[] { "망원경은 멀리 보라고 만든 것인데, 나는 한곳만 보았지." },
            new[] { "하늘이 밝아질수록 나는 잠이 오지 않는구나." },
            new[] { "승천 5단계의 밤 끝이다. 그 아이에게 물어 다오.", "…미안하다. 너에게 맡겨서." },
            new[] { "좋은 아침이구나.", "오늘은 망원경을 닦지 않아도 되겠다." },
        };

        // ---- 맵에 들어설 때 ----

        /// <summary>맵 이름 (1~5맵, 6 = 블랙홀). 보스 후보표(BossPool)와 몹 스킨표의 이름 그대로다.</summary>
        public static readonly string[] MapNames = { "별가루 숲", "달의 뒷면", "성운 바다", "고리 잔해 지대", "스러지는 별", "블랙홀" };

        public static readonly string[] MapLines =
        {
            "매번 똑같이 자라는 숲.",
            "밤을 묶으려고 멈춰 세운 달.",
            "지난 밤들이 흐려져 고인 바다.",
            "누군가 하늘을 지켜보던 자리.",
            "뜨지도 꺼지지도 못하는 해.",
            "밤이 고인 곳.",
        };

        // ---- 보스 ----

        /// <summary>맵 보스가 나타날 때 화면 아래에 뜨는 한 줄 (보스 표시 이름으로 찾는다).</summary>
        public static readonly Dictionary<string, string> BossLines = new Dictionary<string, string>
        {
            { "별빛 고목", "같은 자리에서 같은 밤을 천 번 자란 나무." },
            { "별꽃 여왕", "지지 않는 꽃밭의 주인. 시드는 법을 잊었다." },
            { "반딧별 군주", "꺼진 별 대신 숲을 밝히던 작은 빛들의 왕." },
            { "월식 골렘", "멈춰 선 달을 지키는 문지기." },
            { "달토끼 장군", "달이 다시 돌기를 기다리며 창을 닦는 장군." },
            { "수정 거미 여왕", "달 그늘에 밤을 엮어 두는 거미." },
            { "성운 고래", "태어나지 못한 별들을 품고 헤엄친다." },
            { "신기루 여왕", "지난 밤들의 모습을 비추는 여왕." },
            { "폭풍 가오리 왕", "고인 바다를 휘저어 깨우려는 왕." },
            { "대관측기", "주인을 잃고도 하늘을 놓지 못한 망원경." },
            { "고리 집행자", "'밤을 지켜라'는 명령만 남은 집행자." },
            { "소행성 포식자", "부서진 고리를 주워 삼키는 것." },
            { "스러지는 거성", "꺼지지도 뜨지도 못하는 해." },
            { "잿불 별지기", "마지막 불씨를 지키며 아침을 기다리는 기사." },
            { "별을 삼키는 짐승", "블랙홀 문턱에서 흘린 별을 받아먹는 짐승." },
        };

        /// <summary>최종 보스가 싸움을 시작할 때 하는 말. clears = 지금까지 블랙홀을 깬 횟수.</summary>
        public static string[] SwallowerStart(int clears, bool sawTrueEnding)
        {
            if (sawTrueEnding) return new string[0]; // 진짜 엔딩 뒤: 빈 그림자는 말이 없다 (SwallowerShadow 해설 한 줄만)
            switch (clears)
            {
                case 0: return new[] { "…또 왔구나.", "몇 번째 밤이지?" };
                case 1: return new[] { "지난 밤에도 너는 여기까지 왔다.", "그리고 밤은 끝나지 않았지." };
                case 2: return new[] { "그 노인은 아직도 하늘을 보고 있나." };
                case 3: return new[] { "나는 네가 온 길을 안다.", "나도 걸었던 길이니까." };
                default: return new[] { "아침이 오면 나는 사라진다.", "그래도 너는 계속 오겠지." };
            }
        }

        public const string SwallowerShadow = "빈 그림자가 조용히 고개를 든다.";

        /// <summary>최종 보스 2페이즈 (체력 절반).</summary>
        public static string SwallowerHalf(int clears) =>
            clears == 0 ? "돌려줘. 그 별들은… 내 밤이야." : "별을 놓으면, 아침이 와 버려.";
    }
}
