# 거점 마을(별씨 마을) 그림 v2 (2026-12-08, SH)

예전 마을은 NK가 12/2에 픽셀랩으로 만든 임시 그림(흙 단색, 외곽선 없는 소품)이었다. #101에서 무료 마을 스킨을 지운 뒤 다시 보이게 돼서,
6맵 타일을 다시 만든 방식(`DungeonTiles_v2.md`)으로 땅·건물·소품을 새로 그리고 마을을 36×20칸에서 52×32칸으로 넓혔다.
분위기는 사용자가 고른 **D안: A 등불 흙길 마을 + C 별돌 광장** (아트 가이드 4-3의 거점 색: 따뜻한 어두운 흙, 보라 회색 절벽, 금색 등불).

## 파일

| 파일 | 내용 |
| --- | --- |
| `Assets/Art/Tiles/Hub/Hub_Island.png` | 우주 ↔ 흙 + 절벽 (25칸, 배치는 `Hub_Island_Meta.json` 그대로) |
| `Assets/Art/Tiles/Hub/Hub_Path.png` | 사암 돌길 ↔ 흙 (16칸, `Hub_Path_Meta.json`) |
| `Assets/Art/Tiles/Hub/Hub_Plaza.png` | 별돌 육각 광장 ↔ 흙 (16칸, 메타는 돌길과 같은 배치) |
| `Assets/Art/Tiles/Hub/Hub_Moss.png` | 이끼 잔디 조각 ↔ 흙 (16칸, 메타는 돌길과 같은 배치) |
| `Assets/Art/Tiles/Hub/Hub_Layout.txt` | 53×33 꼭짓점: `.` 우주, `g` 흙, `p` 돌길, `q` 광장, `m` 이끼 (`tools/hub_layout.py`로 만듦) |
| `Assets/Art/Props/Hub/*.png` | 소품 26종 (예전 13종 이름 그대로 새 그림 + 새 13종). 현자·상인은 64px 캐릭터 기준(키 53~55px)으로 그리고 씬에서 ×0.75 (플레이어 Visual과 같은 배율) |
| `Assets/Scripts/Editor/HubVillageBuilder.cs` | 새 배치표, 광장·이끼 칠하기, 속 칸 좌우 반전, 소품 배율·반전·땅 장식 |

## 만든 방법 (픽셀랩 약 230회)

1. 분위기 후보 3장: `create_image_pro_flash` 192×128, 스타일 = 별의아이 대기 그림(칼 지움), 색은 따라 하지 않게.
2. 타일: `create_topdown_tileset` pro 32px low top-down. 스타일 그림 = 후보 그림에서 **땅만 잘라 낸 조각** (하늘이 넓게 든 그림을 쓰면 섬 윗면까지 우주색으로 칠해져 첫 판을 버렸다).
   섬(전환 1.0) id `c12641de`, 흙 base `7869f77f`에 사슬로 돌길 `d7beb7ad`, 광장 `74f29f12`(스타일 C), 이끼 `eb6bd6f1`.
3. 소품: `create_image_pro_flash`, 스타일 = 별의아이 대기 그림 (pixel-tools URL), 크기는 그림마다 64~192.
   NPC는 주민 v2 방식(팔레트 85색 고정, 최대 44색).
4. 0회 후처리 (`Docs/Tiles/tools/`):
   - `hub_tone.py`: 색 하나하나 정확히 바꾸기. 흙 색(섬 시트의 전부-흙 칸에서 모은 색)은 모든 시트에서 같은 식으로 어둡게 → 이음매가 안 보인다. 돌길은 흙보다 한 단계 밝게, 광장 보라는 채도만 낮춤, 금색 줄눈은 그대로.
   - `hub_quant.py`: 네 시트를 한 팔레트 48색으로 (색별 대응이라 같은 땅은 같은 색).
   - `hub_props_post.py`: 소품 44~46색으로 줄이기, 바깥 테두리를 남색-검정 외곽선으로, 너무 밝은 소품(수정·분수·버섯집·꽃) 어둡게. 다시 돌려도 된다 (원본 `raw`에서 만든다).
   - `hub_preview.py`: 유니티 없이 빌더와 같은 규칙으로 마을 전체 그림을 만든다.
   - `hub_props.json` → `hub_props_cs.py` → 빌더의 `Props` 표.
   원본과 미리보기: 프로젝트 파일 `hub-redraw/` (concepts, tiles/raw, props/raw, preview).

점검: `check_art.py tile` 네 시트 OK (밝기 0.16~0.22), `prop` 소품 OK, `npc` 현자·상인 OK. 땅 장식 꽃(Hub_Flowers)만 0.28.

## 씬에 넣기

유니티에서 **AstralKin > 마을(거점) > 씬 새로 만들기 (덮어쓰기)** 를 누르면 `Assets/Scenes/Hub.unity`가 새 배치로 다시 만들어진다
(씬에는 빌더가 만든 것만 있어서 덮어써도 잃는 것이 없다). 새 타일 에셋 `Tiles/Hub_Plaza_*`, `Tiles/Hub_Moss_*`도 이때 생긴다.

## 남은 것 / TEMP

- 배치(건물 자리·크기)는 기획서에 없어서 임시로 정했다. 구역: 가운데 분수 광장, 동쪽 포털 광장, 북쪽 관측소(해금), 북동 시장 거리(상점), 서쪽·남서 주거, 남쪽 정원.
- 집들은 들어갈 수 없는 장식이다. 걷는 주민(HubVillagers)은 돌길과 광장 칸을 걷는다.

## 12/9: 떠 있는 우주섬 → 풀밭 위 사람 사는 마을 (v4)

사용자 피드백: "떠 있는 우주섬 컨셉이 아니었으면", "마을이 퍽퍽하고 답답하다, 사람 사는 마을 느낌이 안 든다". 섬·절벽 타일, 우주 배경 그림, 잠깐 만든 숲 경계 타일은 모두 뺐다.
분위기 후보 A 들판 / B 시장 거리 / C 호숫가 (`/mnt/project-files/hub-redraw/lived-concepts/`) 중 셋을 섞는 추천안으로 짰다.

- 바닥: 밤 풀밭이 기본. PixelLab pro 32px 타일셋 네 장이 같은 풀 base(`5da5336a`)를 사슬로 쓴다:
  돌길 `b22e2237`(사암 base 그대로) / 물 `f9be8275`(호수·개울, 낮은 둑) / 광장 `a105381d`(별돌 base 그대로) / 마당·밭 흙 `63165a99`(흙 base 그대로).
  스타일 그림 = 후보 C의 풀밭·길 조각과 물 조각.
- 색: `hub_tone.py`(돌길·광장·흙은 예전 최종 색 그대로, 풀은 v×0.62, 물은 v×0.85) → `hub_quant.py`로 네 장을 48색 하나로. 돌길 장만 사암이 넓어 평균 밝기 0.26 (나머지 0.20~0.21).
- 배치 `hub_layout.py`: 가운데 시장 광장(분수), 동쪽 포털 광장, 북쪽 관측소 광장, 큰길·뒷길, 서쪽 호수와 모닥불, 남쪽 개울(다리 'k')과 밭. 물 꼭짓점 둘 이상인 칸과 마을 가장자리 한 칸은 막힌 칸.
- 소품: 새로 12종 (2층 집 House4, 빨랫줄, 모닥불, 다리, 노점 2, 배, 우편함, 꽃상자, 둥근 나무, 갈대, 수레). `hub_props_post.py`로 정리, check_art prop 통과. 집 13채를 길 따라 문이 길 쪽을 보게 세웠다. 배치는 `hub_props_place.py` → `hub_props.json` → `hub_props_cs.py`.
- 다리 PNG는 개울이 남북으로 건너가게 90도 돌려 저장했다.
- 미리보기: `hub_preview.py`.

## 12/9: 밤 조명, 동선, 풀밭 덧칠

- 밤 조명: `Assets/Scripts/Meta/Hub/HubMoodLighting.cs` (HubVillage.Awake에서 붙는다). 던전 MoodLit 재질을 바닥·소품·풀밭 덧칠에 입히고, 등불·창문·모닥불 등에 빛을 단다. 미리보기 `Docs/Tiles/tools/hub_light_mock.py <repo> <out>`.
- 그림자: 빛이 위쪽 앞에서 오므로 물건 뒤(화면 위쪽)로 눕힌다 + 발밑 얇은 접지 타원. 가는 소품(가로등, 깃발, 우편함, 표지판, 묘목, 줄등, 빨랫줄)과 사람은 발밑 타원만.
- 물 막기: 물가 칸은 물인 쪽 절반만 막는다(BoxCollider2D, Blocking과 합침). 다리(k) 옆 칸은 물이 하나라도 있으면 막는다.
- 풀밭 덧칠: 풀 타일이 거의 한 색이라 `Hub_GroundPaint.png`(마을 전체 한 장, 풀 타일 색만 사용)를 바닥 바로 위(-31998)에 깐다. 배치를 바꾸면 `python Docs/Tiles/tools/hub_ground_paint.py <repo>`를 다시 돌린다.
