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

## 12/9: 떠 있는 섬 → 외계 숲 속 빈터

사용자가 "떠 있는 우주섬 컨셉이 아니었으면" 해서 섬 가장자리·절벽 타일과 우주 배경 그림을 뺐다. 컨셉 후보 A 바위 분지 / B 거대 외계 숲 / C 담장 + 들판 (`/mnt/project-files/hub-redraw/ground-concepts/`) 중 추천 B를 먼저 넣었다.

- 숲 타일 `Hub_Forest.png`: create_topdown_tileset pro 32px low top-down, 전환 1.0, id `eea68e87`. lower = 흙(섬 세트의 흙 base `7869f77f`를 사슬로 그대로), upper = 외계 숲 지붕, transition = 숲 앞면(나무 밑동). 스타일 그림 = 후보 B의 아래쪽 숲 가장자리 조각.
- 레이아웃 글자는 그대로다. '.'이 이제 우주가 아니라 숲이다. 숲 바로 아래 땅 꼭짓점은 나무 밑동(transition)이 되고, 숲이나 밑동이 걸친 칸은 막힌 칸이다.
- 색: `hub_forest_tone.py`(흙은 hub_earthmap.json으로 다른 장과 같은 색, 숲은 어둡게) → `hub_quant.py`로 숲·돌길·광장·이끼 네 장을 48색 하나로. 네 장 모두 check_art tile 통과 (밝기 0.15~0.22).
- 미리보기: `hub_preview.py`(숲 버전).
- 타일 배치 정보 `Hub_Forest_Meta.json`은 예전 섬 세트 메타(같은 pro 25칸 배열)를 이름만 바꿔 쓴다.
