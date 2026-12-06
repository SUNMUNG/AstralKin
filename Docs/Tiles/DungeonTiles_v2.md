# 던전 타일 v2 (SH, 2026-12-06)

1~5맵과 블랙홀 타일이 별의 아이(64px)보다 퀄리티가 떨어져 보여서 다시 만들었다.

## 왜 바꿨나 (v1 문제)

- 바닥이 거의 한 색 + 1px 점이라 별의 아이의 2~3px 색 덩어리, 3~4단 음영과 안 맞았다.
- 벽에 빛 방향(윗면 하이라이트, 앞면, 아래 그림자)이 없었다.
- 캐릭터 팔레트를 강제로 씌워서 절벽 앞면 등에 엉뚱한 색이 섞였다.
- 바닥 타일이 한 장이라 32px마다 같은 무늬가 반복됐고, 소품·그림자가 없었다.

## 만드는 법 (맵당 약 42생성)

1. 분위기 그림 1장: PixelLab `create_image_pro_flash` 128x128. 1맵은 별의 아이 idle을 style_image로, 나머지 맵은 1맵 분위기 그림을 style_image(색은 안 따라가게 `color_palette=false`)로 썼다. (6)
2. 타일셋: `create_topdown_tileset` pro, 32px, `low top-down`, transition 1.0, **style_image_url = 1번 그림** (팔레트 강제 안 함). (15)
3. 소품 9종: `create_image_pro_flash` 3x3 시트, 1번 그림을 스타일로. (6)
4. 바닥 무늬: 2번 바닥 타일을 이어 받는 평평한 타일셋(16장). 색이 엉뚱하게 나오면 손으로 보정. (15)
5. 밝기 보정(0생성): `tools/tone.py` (2맵 벽 윗면·바닥 낮춤, 5맵 용암 테두리 누그러뜨림, 블랙홀 갈색 벽돌 → 숯색). 1맵 잎 하이라이트는 `room.py --darken --dk=0.4`.

`tools/room.py`는 DungeonSkin과 같은 규칙으로 방 하나를 합성해 미리 보는 도구, `tools/build_unity.py`는 결과물을 저장소(타일 PNG, 무늬 타일, 소품, 테마 에셋)에 넣는 도구다.

## 저장소에 들어간 것

- `Assets/Art/Tiles/Dungeon/<테마>.png`: 새 타일셋. 칸 배치가 v1과 똑같아서 기존 슬라이스·Tile 에셋을 그대로 쓴다.
- `Assets/Art/Tiles/Dungeon/<테마>_Patch.png` + `Tiles/<테마>_Patch_XX.asset`: 바닥 무늬 타일 15장.
- `Assets/Art/Props/Dungeon/<테마>_Decor_01~09.png`: 소품 9종 (발밑 가운데 기준).
- 테마 에셋(`Assets/Data/Dungeons/Theme_*.asset`): 소품 목록 교체, 화면당 소품 8개, `patchTiles`, `patchesPerScreen 5`, `mirrorTiles`, `wallShadow 0.45`.

## PixelLab id

| 맵 | 분위기 그림 job | 타일셋 | 바닥 무늬 |
| --- | --- | --- | --- |
| 1 별가루 숲 | a2132a63 | 90247ef9-46a3-4da2-b0e7-c8c43d6ce7ef | 3082013b-ae0d-4e6e-b6f2-d6fcc51197bd |
| 2 달의 뒷면 | 48364240 | 889752c2-7f0b-49ae-aa15-f58658cea7cd | cbb94686-4181-4cc2-87d5-39a854fd0b76 |
| 3 성운 바다 | c45803e8 | bfd513cf-7b26-40d0-bc9e-7ac27f24225e | 8cf75335-ad64-4e53-94fc-a7feaeb0044d |
| 4 고리 잔해 | d2f85bdd | 2aa2e144-bd48-4229-b402-d37e598d60fe | 9cb4eb7c-8357-486e-b477-87c44d8feadf |
| 5 스러지는 별 | dc6f8085 | d4e444b9-4585-43fb-87f9-6caae8d74dbe | 0f53291c-bb6c-4658-a0f3-4f22af3630b7 |
| 블랙홀 | b0ad099f | 42929de0-974d-4bc5-95a6-46850bb68e89 | ec856aa3-3d59-4325-b217-19e43b204854 |

## 남은 것

- 2맵 벽 윗면이 밝기를 낮춘 뒤 밋밋하다. 블랙홀 벽 앞면이 벽돌 모양이다. 1맵 위쪽 벽이 두 줄 띠라 단조롭다.
- v1 소품(`*_Fern`, `*_Rock` 등)은 이제 테마에서 안 쓰지만 지우지 않았다.

## 장애물 규칙 (12/6 추가)

벽 타일은 32픽셀 칸 꼭짓점에 맞춰 칠한다. 그래서 장애물은
- 방 왼쪽 아래 기준 x, y가 32의 배수,
- 너비·높이가 32의 배수, 높이는 64 이상
이어야 화면에 충돌과 같은 모양으로 그려진다. 맞지 않으면 `DungeonSkin`이 콘솔에 경고를 남긴다.
한 화면짜리 전투 방(Room_Battle_02~10, Room_Elite_TEMP)의 장애물은 이 규칙에 맞게 옮겼다 (32px 높이 → 64px, 최대 16px 이동).
