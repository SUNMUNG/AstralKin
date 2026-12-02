# AstralKin 폴더 구조

`Assets/` 아래 폴더를 어디에 무엇을 두는지 정리했다. 폴더 구조는 SH 담당이다 (CLAUDE.md 1-1).
NK가 먼저 만든 `Scripts/`, `Data/`, `Prefabs/` 안의 폴더는 그대로 두고, 그 옆에 SH 쪽 폴더를 더했다.
아직 비어 있는 폴더는 Git이 빈 폴더를 저장하지 않아서 `.gitkeep` 파일을 넣어 두었다. 파일이 들어가면 지워도 된다.

```
Assets/
├─ Art/                 최종 그림 (SH)
│  ├─ Characters/       플레이어 캐릭터·형태 스프라이트와 모션
│  ├─ Enemies/          몹·엘리트·보스
│  ├─ Effects/          이펙트
│  ├─ Tiles/            바닥·벽 타일, 바이옴 배경
│  ├─ Props/            상자 같은 방 안 소품
│  └─ UI/               HUD·메뉴·아이콘
├─ Audio/               소리 (SH)
│  ├─ Music/
│  └─ SFX/
├─ Data/                ScriptableObject 같은 데이터 에셋
│  ├─ Player/           (NK) 캐릭터 설정
│  ├─ Items/            (NK) 아이템 데이터
│  ├─ Enemies/          (SH) 적 수치
│  ├─ Shop/             (SH) 상점 수치
│  └─ Rooms/            (SH) 방 배치·노드 지도 설정
├─ Prefabs/
│  ├─ Player/           (NK)
│  ├─ Net/              (NK) 네트워크 세션
│  ├─ Inventory/        (NK) 궤도 인벤토리·보관함
│  ├─ Camera/           (SH) 메인 카메라
│  ├─ Enemies/          (SH)
│  ├─ Rooms/            (SH) 전투 방 배치 10개, 특수 방
│  ├─ Map/              (SH) 한 판 진행(RunDirector)
│  ├─ Shop/             (SH) 재화·바닥 아이템·보상 상자·상점
│  └─ UI/               (SH) HUD
├─ Scenes/              실제 게임 씬
├─ Scripts/
│  ├─ Shared/           두 사람이 같이 쓰는 인터페이스·데이터 형식 (바꿀 때 둘 다 확인)
│  ├─ Player/           (NK)
│  ├─ Combat/           (NK)
│  ├─ Net/              (NK) 멀티 접속
│  ├─ Inventory/        (NK) 궤도 인벤토리(회전·축 효과·빙고)·보관함, UI/ 는 인벤토리 화면
│  ├─ Camera/           (SH) 방 고정 카메라
│  ├─ Rooms/            (SH) 방, 방 클리어 판정, 문, 장애물
│  ├─ Map/              (SH) 노드 지도 생성, 한 판 진행(방 이어지기, 갈림길)
│  ├─ Enemies/          (SH) 적 AI·패턴
│  ├─ Shop/             (SH) 판 안 재화, 바닥 아이템(줍기·내려놓기), 보상 상자, 상점
│  ├─ UI/               (SH) HUD·노드 지도 화면·고르기 화면(진화·보상)·메뉴·옵션
│  ├─ Vfx/              (SH) 그림 이펙트 재생 (대시 잔상 등), Shaders/ 는 이펙트 셰이더
│  └─ Editor/           에디터 전용 도구 (게임 빌드에 안 들어감)
├─ Settings/            URP 렌더러 설정 (Unity 템플릿)
└─ _Test/               테스트 전용. 실제 게임 씬·프리팹에서 참조하지 않는다
   ├─ SH/
   └─ NK/
```

앞으로 생길 것: 거점·메타·세이브(`Scripts/Meta/`), 번역(`Localization/`)은 그 단계에서 같은 방식으로 만든다.

## 규칙

- 담당자 표시가 있는 폴더는 그 사람만 고친다. 상대 폴더가 필요하면 담당자에게 요청한다 (CLAUDE.md 1-1).
- 임시 그림과 임시 코드는 이름에 `_TEMP`를 붙이거나 `_Test/<이름>/`에 둔다 (CLAUDE.md 1-2).
- 에셋을 옮기거나 이름을 바꿀 때는 꼭 Unity 에디터 안에서 한다. 탐색기에서 옮기면 `.meta` 연결이 깨진다.
- 폴더를 새로 만들면 같은 이름의 `.meta` 파일도 같이 커밋한다.

## 스프라이트 가져오기 기본값

`Assets/Scripts/Editor/SpriteImportDefaults.cs`가 프로젝트에 **처음 들어오는** 그림 파일에 자동으로 넣는다.

| 항목 | 값 |
| --- | --- |
| Texture Type | Sprite (2D and UI) |
| Pixels Per Unit | 32 |
| Filter Mode | Point (no filter) |
| Compression | None |
| Generate Mip Maps | 끔 |
| Wrap Mode | Clamp |

이미 가져온 그림은 바꾸지 않는다. 기존 그림에 넣으려면 Project 창에서 그림을 선택하고 메뉴 **AstralKin > 스프라이트 기본값 적용 (선택한 그림)**을 누른다.
여러 장으로 잘라 둔 시트(Sprite Mode = Multiple)는 자른 정보를 그대로 둔다.

## 해상도

메인 카메라 프리팹 `Assets/Prefabs/Camera/MainCamera.prefab`의 Pixel Perfect Camera가 처리한다.

| 설정 | 값 | 이유 |
| --- | --- | --- |
| Assets Pixels Per Unit | 32 | 스프라이트 PPU와 같게 |
| Reference Resolution | 640×360 | 게임 내부 해상도 (한 화면) |
| Crop Frame | Windowbox | 정수 배율만 쓰고 남는 가장자리는 검게 |

| 모니터 | 배율 | 게임 화면 |
| --- | --- | --- |
| 1920×1080 (FHD) | 3배 | 1920×1080, 딱 맞음 |
| 2560×1440 (QHD) | 4배 | 2560×1440, 딱 맞음 |
| 1366×768 | 2배 | 1280×720, 가운데 두고 가장자리 검게 |

## 네임스페이스

`AstralKin.<폴더>`를 기본으로 하되, Unity 이름과 겹치는 것은 피한다.
`AstralKin.Camera`로 하면 NK 코드의 `Camera`(UnityEngine.Camera)가 깨지므로 카메라 스크립트는 `AstralKin.Rooms`에, HUD는 `AstralKin.GameUI`에 둔다.

## 멀티에서 누가 무엇을 정하나 (SH 3단계)

NK의 접속·플레이어 동기화(PR #9) 위에 세계 쪽을 얹은 규칙이다.

| 무엇 | 누가 정하나 | 다른 PC는 |
| --- | --- | --- |
| 방 상태(준비·싸움·클리어), 웨이브, 적 소환 | 방장 | 상태를 받아서 문을 열고 닫는다 |
| 적의 움직임·체력·공격 시점 | 방장 | 위치(NetworkTransform)와 체력을 받아서 보여 준다 |
| 플레이어가 적을 때림 | 때린 사람 화면에서 맞음 판정 → 방장이 체력을 깎음 | 깎인 체력을 받는다 |
| 적의 공격이 플레이어를 맞힘 | 맞는 사람 화면 (플레이어 체력이 그 사람 PC에서 계산되므로) | 체력은 NK의 동기화로 받는다 |
| 재화 | PC마다 자기 몫이 따로 떨어지고 자기 지갑에 들어간다 (질답지 9-5) | 보내지 않는다 |
| 바닥 아이템 | 방장이 놓고, 누가 주울지 정한다. 각자 드랍은 그 사람만 보고 줍는다 | 내려놓은 아이템은 누구나 줍는다 |
| 인원에 따른 적 체력·적 수 | `Data/Enemies/PartyScaling` (1~4명, 값은 TEMP) | |

적·방·바닥 아이템 프리팹은 네트워크 오브젝트라 `Assets/DefaultNetworkPrefabs.asset`에 들어 있어야 한다. 투사체와 재화는 PC마다 따로 만드는 보통 오브젝트다.
