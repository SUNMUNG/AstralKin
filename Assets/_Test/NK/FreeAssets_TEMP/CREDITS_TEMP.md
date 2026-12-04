# 임시 무료 에셋 출처 (TEMP, NK 2026-12-04)

이 폴더의 그림·소리는 **테스트용 임시 에셋**이다. 최종 그림·소리로 출시하지 않는다 (CLAUDE.md 1-2). 최종 그림·소리(SH 담당)가 나오면 이 폴더째 지운다.
아트 스타일(CLAUDE.md 1-3, 별의 아이 64px)과 다르다는 것을 알고 NK가 넣기로 했다 (12/4).

| 에셋 | 제작자 | 출처 | 라이선스 | 쓴 곳 (파일 이름) |
|---|---|---|---|---|
| Ninja Adventure - Asset Pack | Pixel-Boy, AAA | https://pixel-boy.itch.io/ninja-adventure-asset-pack | CC0 1.0 | 1~5맵·블랙홀 몹과 보스 (`Free_TEMP/mob_*`, `boss_*`, 1맵 별빛 고목 → `boss_GiantBamboo`), 마을 풀·흙길 타일과 나무·덤불·수정·던전 바닥 소품 (`NKFree_TEMP/na_floor`, `na_nature`), 마을 NPC·상점 주인 (`NKFree_TEMP/npc_*`), 효과음 (`sfx_attack`, `heavy`, `skill`, `ult`, `dash`, `hurt`, `down`, `revive`, `item`, `evolve`, `enemy_hit`, `room_clear`, `map_clear`, `result`, `coin`), 보스 음악 (`music_boss`, 원래 이름 "17 - Fight"), 칼질·연기 이펙트 (`NKFree_TEMP/fx_na_*`) |
| 16x16 DungeonTileset II (v1.7) | 0x72 | https://0x72.itch.io/dungeontileset-ii | CC0 1.0 (코드는 MIT) | 던전 방 바닥·벽·벽 장식·해골 (`NKFree_TEMP/x72_dungeon`) |
| Sci-Fi Sounds | Kenney | https://opengameart.org/content/sci-fi-sounds (kenney.nl) | CC0 1.0 | `sfx_enemy_die` (explosionCrunch_000), `sfx_fight_start` (forceField_000) |
| Outer Space Loop | wipics | https://opengameart.org/content/outer-space-loop | CC0 (Public Domain) | 판 진행 음악 (`music_run`) |
| Free Pixel Effects | cs5475 | https://github.com/cs5475/free-pixel-effects | CC0 1.0 | 타격·폭발·마법 이펙트 (`NKFree_TEMP/fx_hit_spark_*`, `fx_explosion_*`, `fx_magic_*`) |
| Pixel Magic Effects | Foozle (lordfitoi) | https://foozlecc.itch.io/pixel-magic-sprite-effects | CC0 1.0 | 진화 이펙트 (`NKFree_TEMP/fx_foozle_portal`, 낱장 10개를 한 줄로 붙임) |
| TINY QUESTERS — Free Warrior | Bobddadoo | https://bobddadoo.itch.io/tiny-questers-warrior | 상업용 무료, 출처 표기 선택. **재판매·에셋 단독 재배포 금지, AI 학습 금지** | 플레이어 모션 (`NKFree_TEMP/warrior_*`) |

Tiny Questers 라이선스 원문의 표기 예: "Pixel art by Bobddadoo https://bobddadoo.itch.io".
비공개 저장소의 게임 안에서만 쓴다. 이 그림을 따로 묶어 다른 곳에 올리지 않는다.

## 받기만 하고 쓰지 않은 것

Kenney Interface Sounds, 85 Music Jingles, 50 RPG sound effects (CC0), yd "Observing The Star" (CC0)는 내려받았지만 지금 연결할 곳이 없어 저장소에 넣지 않았다.

## 바꾼 것

- 파일 이름에 `_TEMP`를 붙였다. 그림 내용은 바꾸지 않았다 (Foozle 포털만 낱장을 한 줄 띠로 이어 붙였다).
- 몹은 16px 그림을 원래 몹 그림 키에 맞춰 늘려 그린다 (정수배가 아니라 픽셀이 고르지 않을 수 있다).
- 전사는 원래 그림 크기(PPU 32, 1배)로 그린다.
- 던전 타일(0x72)은 원래 크기(16px = 0.5유닛), 마을 땅·나무(Ninja Adventure)는 2배, 덤불·수정은 4배, NPC는 1.5배(플레이어 키에 맞춤)로 그린다.
- 던전 타일은 맵마다 색을 곱해(틴트) 분위기를 다르게 한다. 그림 파일은 바꾸지 않았다.
