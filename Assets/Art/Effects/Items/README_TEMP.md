# 아이템 효과 이펙트 1차 그림 (TEMP, 2026-12-08)

PixelLab 이펙트 도구(vfx_workbench, 0젠)로 만들고 공용 팔레트(85색)에 맞춘 시트. 반투명 픽셀 없음, `check_art.py vfx` 16개 통과.
사용자가 "괜찮은 걸로 임시 적용"을 맡겨서 Claude가 고른 안이다 (비교 페이지: https://claude.ai/artifact/Woxyfr9RQrXJ3dwwowShdT).
코드: `Assets/Scripts/Combat/ItemFxArt.cs` (칸 크기·기준점·재생 속도가 여기 있다). PixelLab My effects에 "AstralKin item … TEMP" 이름으로 원본이 있다.

| 파일 (Resources/ItemFx/) | 쓰는 곳 | 칸 | 장 | fps | 기준점 |
| --- | --- | --- | --- | --- | --- |
| `area_A_<색>.png` 6벌 | 장판 (AreaVfx: 불길·블랙홀·오로라 흔적·성운·열기) 반복 | 100×56 | 12 | 12 | (50,30) |
| `ring_A_<색>.png` 6벌 | 아이템 고리 (RingBurstVfx.SpawnItem, CastKind.ItemRing) | 112×72 | 9 | 24 | (56,38) |
| `burst_C.png` | E 돌진 끝 폭발·연성 이어 베기 (CastKind.Burst) | 116×66 | 12 | 16 | (58,34) |
| `fx_meteor_air.png` + `fx_meteor_ground.png` | 황금 유성 (MeteorStrike, CastKind.ItemMeteor, 12/9 교체). 공중 시트는 캐릭터 위(4900), 바닥 시트(데워지는 땅 예고·구덩이·균열)는 캐릭터 아래(-30990). 11번째 칸(0부터 10)이 착지. 비교 페이지: https://claude.ai/artifact/UHBQxMPvGfTAssyR61n2Q8 | 136×143 / 128×57 | 36 | 20 | (58,124) / (68,27) |
| `starburst_flash.png` | 별 폭발 시작 섬광 | 48×48 | 2 | 16 | (24,24) |
| `starburst_comet.png` | 별 폭발에서 날아가는 별 (머리가 +x) | 33×10 | 1 | – | 머리 |
| `itemwave_a0/a22/a45/a67.png` | 검술교본 검기 (CastKind.ItemWave, ItemFxArt.DressItemWave). 별의아이 R 검기 그림을 보라색(공용 팔레트 4a2b7b·60469a·7d52b7·a08ae2·c683ed)으로 바꾼 것. 0·22.5·45·67.5도, 90도씩 돌려 16방향. 크기 1배 | 96×96 | 8 | 15 | (48,48) |

색 6벌: star(원본 하늘색), fire, void, nebula, sun, moon. 원본 하늘색 단계(2a2760…92e8fa)만 바꾸고 외곽선·금별은 그대로 둔다.
시트 순서: 왼쪽 위에서 오른쪽으로, 다음 줄.

남은 일 (임시라서): 크기는 게임 반지름에 맞춰 늘이고 줄인다(정수배 아님) → 크기별로 다시 뽑기. 고드름 얼음은 아직 코드 도형 (유성 예고 원판은 12/9 황금 유성 그림이 있으면 감춘다).
