using System.Collections.Generic;

namespace AstralKin.GameUI
{
    /// <summary>
    /// 화면 글 번역 (12/8 SH ⑪). 한국어 글을 열쇠로 영어 글을 찾는다. 표에 없는 글은 한국어 그대로 둔다.
    /// MenuKit.Label이 만들 때 한 번 거치므로 메뉴·창·버튼 글은 따로 손대지 않아도 바뀐다. 나중에 바뀌는 글은 Loc.T로 감싼다.
    /// TEMP: 영어 글은 임시 번역이고, 지금은 타이틀·옵션·일시 정지·자주 쓰는 버튼만 있다. 게임 안 글(아이템·시너지·HUD)은 아직 한국어.
    /// </summary>
    public static class Loc
    {
        public static bool English => GameSettings.Language == GameSettings.GameLanguage.English;

        /// <summary>지금 언어로 바꾼 글. 영어가 아니거나 표에 없으면 그대로.</summary>
        public static string T(string ko)
        {
            if (string.IsNullOrEmpty(ko) || !English) return ko;
            return En.TryGetValue(ko, out var en) ? en : ko;
        }

        static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            // 타이틀
            { "시작하기", "Start" },
            { "참가하기", "Join" },
            { "옵션", "Options" },
            { "게임 종료", "Quit Game" },
            { "혼자 방을 열고 마을로 간다.\n친구는 나중에 들어올 수 있다.", "Open a room and go to the village.\nFriends can join later." },
            { "방을 연 스팀 친구나\n방장 IP 주소로 들어간다.", "Join a Steam friend's room\nor the host's IP address." },
            { "화면·소리·게임·조작 키를 바꾼다.", "Change screen, sound, game and controls." },
            { "게임을 끝낸다.", "Quit the game." },
            { "[Enter] 고르기   [Esc] 뒤로", "[Enter] Select   [Esc] Back" },
            { "스팀 친구 방", "Steam Friends' Rooms" },
            { "방장 IP 주소로 참가", "Join by Host IP" },
            { "참가", "Join" },
            { "뒤로", "Back" },
            { "방을 연 친구가 없다.\n친구가 '시작하기'를 누르면 여기에 보인다.", "No friend has a room open.\nIt shows here when a friend presses 'Start'." },
            { "스팀이 꺼져 있어 IP로만 참가할 수 있다.", "Steam is off. You can only join by IP." },
            { "마을 씬이 아직 빌드 설정에 없다.", "The village scene is not in the build settings yet." },
            // 옵션
            { "화면", "Screen" },
            { "소리", "Sound" },
            { "게임", "Game" },
            { "조작 키", "Controls" },
            { "화면 모드", "Screen Mode" },
            { "전체 화면", "Fullscreen" },
            { "창 모드", "Windowed" },
            { "창 크기", "Window Size" },
            { "수직 동기화", "V-Sync" },
            { "에디터에서는 화면 모드·창 크기가 바뀌지 않는다.", "Screen mode and window size don't change in the editor." },
            { "전체 소리", "Master Volume" },
            { "배경음", "Music" },
            { "효과음", "Sound Effects" },
            { "소리가 아직 없어서 크기 값만 저장한다.", "There is no sound yet, so only the volume is saved." },
            { "피격 점멸", "Hit Flash" },
            { "히트스톱", "Hit Stop" },
            { "화면 흔들림", "Screen Shake" },
            { "캐릭터 윤곽 빛 (림라이트)", "Character Rim Light" },
            { "가려질 때 실루엣", "Silhouette When Hidden" },
            { "다른 사람 이펙트", "Others' Effects" },
            { "같이 하는 사람의 공격·스킬 이펙트만 옅게 하거나 끈다.", "Fade or hide only your partners' attack and skill effects." },
            { "피해 숫자", "Damage Numbers" },
            { "전부", "All" },
            { "줄임", "Reduced" },
            { "끔", "Off" },
            { "내 것만", "Mine Only" },
            { "언어", "Language" },
            { "이동", "Move" },
            { "조준", "Aim" },
            { "마우스", "Mouse" },
            { "기본 공격", "Attack" },
            { "왼쪽 클릭 (누르면 연사)", "Left Click (hold to repeat)" },
            { "강공격", "Heavy Attack" },
            { "오른쪽 클릭 (모으기)", "Right Click (charge)" },
            { "대시", "Dash" },
            { "스킬", "Skill" },
            { "궁극기", "Ultimate" },
            { "소모품", "Consumables" },
            { "인벤토리", "Inventory" },
            { "큰 지도", "Map" },
            { "동료 일으키기", "Revive Ally" },
            { "F (길게)", "F (hold)" },
            { "메뉴", "Menu" },
            // 조작 키 바꾸기 (12/9 NK). TEMP 번역
            { "위로 이동", "Move Up" },
            { "아래로 이동", "Move Down" },
            { "왼쪽 이동", "Move Left" },
            { "오른쪽 이동", "Move Right" },
            { "스킬 1", "Skill 1" },
            { "스킬 2", "Skill 2" },
            { "상호작용", "Interact" },
            { "소모품 1", "Consumable 1" },
            { "소모품 2", "Consumable 2" },
            { "소모품 3", "Consumable 3" },
            { "소모품 4", "Consumable 4" },
            { "캐릭터 정보", "Character Info" },
            { "별빛 나무", "Starlight Tree" },
            { "핑 찍기", "Ping" },
            { "왼쪽 클릭", "Left Click" },
            { "오른쪽 클릭", "Right Click" },
            { "휠 클릭", "Wheel Click" },
            { "마우스 뒤로", "Mouse Back" },
            { "마우스 앞으로", "Mouse Forward" },
            { "키 입력…", "Press a key…" },
            { "키 칸을 누른 뒤 새 키를 누른다. Esc는 취소.", "Click a key box, then press the new key. Esc cancels." },
            { "새 키나 마우스 버튼을 누른다. Esc는 취소.", "Press a new key or mouse button. Esc cancels." },
            { "'{0}'와(과) 키를 맞바꿨다.", "Swapped keys with '{0}'." },
            { "모든 키를 처음 값으로 되돌렸다.", "All keys were reset to default." },
            { "기본값으로", "Defaults" },
            { "조준: 마우스  ·  메뉴: Esc (고정)", "Aim: Mouse  ·  Menu: Esc (fixed)" },
            // 일시 정지·확인
            { "일시 정지", "Paused" },
            { "계속하기", "Resume" },
            { "도감", "Codex" }, // 12/9 NK: ESC 메뉴 도감 버튼
            { "마을로 돌아가기", "Return to Village" },
            { "타이틀로", "To Title" },
            { "같이 하는 중이라 게임은 계속 흐른다", "The game keeps running in co-op" },
            { "돌아가기", "Return" },
            { "나가기", "Leave" },
            { "끝내기", "Quit" },
            { "취소", "Cancel" },
            { "지금 판을 끝내고 마을로 돌아갈까요?", "End this run and return to the village?" },
            { "타이틀로 나갈까요?", "Leave to the title?" },
            { "지금 판을 끝내고 타이틀로 나갈까요?", "End this run and leave to the title?" },
            { "게임을 끝낼까요?", "Quit the game?" },
            { "지금 판을 끝내고 게임을 끝낼까요?", "End this run and quit the game?" },
            // 자주 쓰는 버튼
            { "닫기", "Close" },
            { "확인", "OK" },
            { "계속", "Continue" },
            { "[Esc] 닫기", "[Esc] Close" },
            // 캐릭터 선택 (12/8 ⑨)
            { "캐릭터 선택", "Characters" },
            { "이 캐릭터로", "Choose" },
            { "근접", "Melee" },
            { "잠김", "Locked" },
            { "고름", "Selected" },
        };
    }
}
