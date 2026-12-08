# 임시 무료 소리 출처 (TEMP, NK 2026-12-04)

이 폴더의 그림·소리는 **테스트용 임시 에셋**이다. 최종 그림·소리로 출시하지 않는다 (CLAUDE.md 1-2). 최종 그림·소리(SH 담당)가 나오면 이 폴더째 지운다.
아트 스타일(CLAUDE.md 1-3, 별의 아이 64px)과 다르다는 것을 알고 NK가 넣기로 했다 (12/4).

| 에셋 | 제작자 | 출처 | 라이선스 | 쓴 곳 (파일 이름) |
|---|---|---|---|---|
| Ninja Adventure - Asset Pack | Pixel-Boy, AAA | https://pixel-boy.itch.io/ninja-adventure-asset-pack | CC0 1.0 | 효과음 (`sfx_attack`, `heavy`, `skill`, `ult`, `dash`, `hurt`, `down`, `revive`, `item`, `evolve`, `enemy_hit`, `room_clear`, `map_clear`, `result`, `coin`), 보스 음악 (`music_boss`, 원래 이름 "17 - Fight") |
| Sci-Fi Sounds | Kenney | https://opengameart.org/content/sci-fi-sounds (kenney.nl) | CC0 1.0 | `sfx_enemy_die` (explosionCrunch_000), `sfx_fight_start` (forceField_000) |
| Outer Space Loop | wipics | https://opengameart.org/content/outer-space-loop | CC0 (Public Domain) | 판 진행 음악 (`music_run`) |


## 받기만 하고 쓰지 않은 것

Kenney Interface Sounds, 85 Music Jingles, 50 RPG sound effects (CC0), yd "Observing The Star" (CC0)는 내려받았지만 지금 연결할 곳이 없어 저장소에 넣지 않았다.

## 바꾼 것

- 파일 이름에 `_TEMP`를 붙였다. 그림 내용은 바꾸지 않았다 (Foozle 포털만 낱장을 한 줄 띠로 이어 붙였다).
- 몹은 16px 그림을 원래 몹 그림 키에 맞춰 늘려 그린다 (정수배가 아니라 픽셀이 고르지 않을 수 있다).
- 던전 타일(0x72)은 원래 크기(16px = 0.5유닛), 마을 땅·나무(Ninja Adventure)는 2배, 덤불·수정은 4배, NPC는 1.5배(플레이어 키에 맞춤)로 그린다.
- 던전 타일은 맵마다 색을 곱해(틴트) 분위기를 다르게 한다. 그림 파일은 바꾸지 않았다.

## 12/7 SH 정리

- 저장소가 **공개**라서, 재배포를 금지하는 TINY QUESTERS Free Warrior(Bobddadoo) 그림과 그 그림을 플레이어에 입히는 코드를 뺐다. 이 폴더의 남은 에셋은 모두 CC0다.
- 1맵 몹·보스 교체를 뺐다 (1맵은 별의 아이 기준 64px 그림이 있다).
- 플레이어 공격·스킬·대시·피격·일어남 이펙트를 뺐다 (별의 아이 전용 이펙트와 겹친다). 쓰지 않게 된 그림 파일도 지웠다.

## 12/8 SH: 무료 그림 전부 지움

사용자 요청으로 이 폴더의 **그림은 모두 지웠다** (2~5맵·블랙홀 몹 겉모습, 마을 땅·나무·덤불·수정·NPC·걷는 마을 사람, 상점 주인, 던전 0x72 타일, 몹 타격·처치·아이템·진화 이펙트). 그 그림을 입히던 `NKWorldSkin_TEMP.cs`, `NKFreeAssets_TEMP.cs`, SH `FreeAssets_TEMP`의 몹 겉모습 코드와 그림 가져오기 설정(`FreeAssetImport_TEMP.cs`)도 지웠다. 남은 것은 위 표의 **소리**뿐이다.
위 "바꾼 것" 가운데 몹·타일·NPC 크기 이야기는 지운 그림에 대한 기록이다.
