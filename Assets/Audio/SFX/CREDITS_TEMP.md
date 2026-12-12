# 효과음 출처 (TEMP, NK 2026-12-12 무료 CC0 소리로 바꿈)

`Resources/Sfx_TEMP/`의 효과음 55개는 모두 **CC0(퍼블릭 도메인) 무료 소리**에서 골라 다듬은 **임시 소리**다. CC0라서 상업용(Steam 판매)에도 쓸 수 있고, 출처 표기 의무도 없다 (그래도 아래에 모두 적는다). 공개 저장소에 올려도 된다.
최종 소리는 SH가 정한다. 소리를 바꿀 때는 같은 이름(`sfx_<이름>_TEMP.wav`)의 파일을 바꾸면 된다 (코드는 그대로). 새 소리는 `Assets/Scripts/Sound/Sfx.cs` 표에 한 줄 + 파일.

## 바꾼 이유

12/9·12/10에는 PixelLab으로 만든 소리를 썼다. 12/12 NK 요청("효과음 무료에셋 찾아서 적용해줘")으로 55개를 모두 무료 에셋 소리로 바꿨다. PixelLab 소리 파일은 지웠다 (git 기록 `a559169`에 남아 있다).
12/10 피드백("강철처럼 까랑까랑")을 따라 금속·종·동전처럼 높게 울리는 소리는 되도록 피하고, 신스·마법·하프·피치카토처럼 부드러운 소리를 골랐다.

## 쓴 소리 묶음 (모두 CC0 1.0)

| 묶음 | 만든 사람 | 출처 | 쓴 곳 |
|---|---|---|---|
| Interface Sounds | Kenney | https://kenney.nl/assets/interface-sounds (받은 곳: https://opengameart.org/content/interface-sounds) | `ult_ready`, `stardust_short`, `interact`, `cards_show`, `slot_spin`, `inv_place`, `inv_remove`, `inv_rotate`, `meta_buy`, `ui_hover`, `ui_click`, `ui_open`, `ui_close` |
| Digital Audio (63 Digital sound effects) | Kenney | https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc | `charge_full`, `hurt`, `door_pass`, `slot_stop` |
| Sci-Fi Sounds | Kenney | https://opengameart.org/content/sci-fi-sounds | `heavy`, `fight_start`, `wall_break` |
| 85 Music Jingles | Kenney | https://opengameart.org/content/85-short-music-jingles | `room_clear`, `game_over` |
| 80 CC0 RPG SFX | rubberduck | https://opengameart.org/content/80-cc0-rpg-sfx | `skill_q`, `coin`, `wall_hit`, `buy` |
| 50 CC0 retro / synth SFX | rubberduck | https://opengameart.org/content/50-cc0-retro-synth-sfx | `charge_start` |
| 100 CC0 SFX | rubberduck | https://opengameart.org/content/100-cc0-sfx | `enemy_hit` |
| RPG Sound Pack | artisticdude | https://opengameart.org/content/rpg-sound-pack | `enemy_die` |
| Swishes Sound Pack | artisticdude | https://opengameart.org/content/swishes-sound-pack | `attack`, `skill_dash`, `dash` |
| Magic Spell SFX | jaggedstone | https://opengameart.org/content/magic-spell-sfx | `ult`, `down`, `revive`, `portal_open`, `seal_open`, `synergy_on` |
| Magic Words / Healing sound effect | spring-spring | https://opengameart.org/content/magic-words-healing-sound-effect | `skill_heal` |
| 3 Dark Magic Spells | qubodup | https://opengameart.org/content/3-dark-magic-spells | `boss_appear` |
| Atmospheric Interaction Sound Pack (Krank) | qubodup | https://opengameart.org/content/atmospheric-interaction-sound-pack | `spoke_lock` |
| Win Jingle | fupi | https://opengameart.org/content/win-jingle | `boss_die`, `map_clear`, `run_clear`, `result` |
| 7 Assorted Sound Effects (Menu, Level Up) | joth | https://opengameart.org/content/7-assorted-sound-effects-menu-level-up | `item_get`, `item_get_high`, `deny`, `evolve`, `card_pick` |
| Positive Sound | ezduzziteh | https://opengameart.org/content/positive-sound | `consumable_use` |
| Fantasy Magic Spell | almitory | https://opengameart.org/content/fantasy-magic-spell | `chest_open` |
| Teleport Spell | ogrebane | https://opengameart.org/content/teleport-spell | `warp` |
| Bell dings/chimes | pwl | https://opengameart.org/content/bell-dingschimes | `ping`, `shop_open` |

CC0 1.0: https://creativecommons.org/publicdomain/zero/1.0/ . 모두 2026-12-12에 OpenGameArt 페이지에서 라이선스가 CC0 하나뿐인 것만 골랐다 (Kenney 묶음 안의 `License.txt`도 CC0).

## 바꾼 기록

- 12/12 NK: 강공격(`heavy`) 소리를 바꿔 달라고 해서 RPG Sound Pack `magic1.wav` → 50 CC0 retro / synth SFX `synth_laser_04.ogg`로 바꿨다.
- 12/12 NK: 강공격을 한 번 더, 강공격 모으기 시작(`charge_start`)도 바꿔 달라고 해서 강공격 → 37 Hits/Punches `hit37`(묵직한 타격음), 모으기 시작 → Magic Spell SFX `magical_5`(점점 올라가는 마법 소리)로 바꿨다.
- 12/12 NK: 강공격·모으기 소리를 한 번 더 바꿔 달라고 해서 강공격 → 3 Dark Magic Spells `fout-02`(마법 폭발), 모으기 시작 → `synth_misc_05`(올라가는 신스), 가득 모임 → 60 CC0 Sci-Fi SFX `sfx_08a`로 바꿨다.
- 12/12 NK: 한 번 더 바꿔 달라고 해서 강공격 → Sci-Fi Sounds `laserLarge_000`, 모으기 시작 → `power_up_03`, 가득 모임 → Digital Audio `powerUp7`로 바꿨다. 후보 듣기 페이지를 따로 만들어 NK가 귀로 고르게 했다.

## 다듬은 것 (모든 파일 공통)

- 모노로 바꾸고, 40Hz 아래를 자르고, **7kHz 위를 줄였다** (날카로운 고음 방지). 앞뒤 무음을 자르고, 앞 3ms·뒤 40ms 페이드, 소리 크기를 서로 비슷하게 맞췄다 (16비트 44.1kHz WAV).
- 긴 소리와 자주 나는 소리는 아래 표의 길이로 잘랐다 (자른 곳은 끝 0.12초 페이드).
- AI(Claude)는 소리를 들을 수 없어 이름·파형(길이·크기·음역대)만 보고 골랐다. **사람 귀로 듣는 확인은 아직 안 했다.** 게임 중 F4(시험 패널)로 하나씩 들어 볼 수 있다. 마음에 안 드는 소리는 이름을 알려 주면 같은 묶음의 다른 소리로 바꾼다.

## 목록

| 파일 | 언제 | 묶음 | 원래 파일 | 길이(초) |
|---|---|---|---|---|
| `sfx_attack_TEMP.wav` | 기본 공격 | Swishes Sound Pack | `swish-11.wav` | 0.07 |
| `sfx_heavy_TEMP.wav` | 강공격 | Sci-Fi Sounds | `laserLarge_000.ogg` | 0.43 |
| `sfx_charge_start_TEMP.wav` | 강공격 모으기 시작 | 50 CC0 retro / synth SFX | `power_up_03.ogg` | 0.53 |
| `sfx_charge_full_TEMP.wav` | 강공격 가득 모임 | Digital Audio (63 Digital sound effects) | `powerUp7.mp3` | 0.28 |
| `sfx_skill_q_TEMP.wav` | Q 검기 | 80 CC0 RPG SFX | `spell_01.ogg` | 0.5 |
| `sfx_skill_heal_TEMP.wav` | E 회복 | Magic Words / Healing sound effect | `health_restore.wav` | 1.4 |
| `sfx_skill_dash_TEMP.wav` | E 돌진 베기 | Swishes Sound Pack | `swish-3.wav` | 0.1 |
| `sfx_ult_TEMP.wav` | R 사용 | Magic Spell SFX | `magical_3.ogg` | 1.8 |
| `sfx_ult_ready_TEMP.wav` | R 게이지 가득 | Interface Sounds | `confirmation_004.ogg` | 0.48 |
| `sfx_dash_TEMP.wav` | 대시 | Swishes Sound Pack | `swish-9.wav` | 0.11 |
| `sfx_hurt_TEMP.wav` | 피격 | Digital Audio (63 Digital sound effects) | `phaserDown1.mp3` | 0.35 |
| `sfx_down_TEMP.wav` | 쓰러짐 | Magic Spell SFX | `magical_4.ogg` | 1.5 |
| `sfx_revive_TEMP.wav` | 일어남 | Magic Spell SFX | `magical_1.ogg` | 1.59 |
| `sfx_stardust_short_TEMP.wav` | 별가루 부족 | Interface Sounds | `question_004.ogg` | 0.32 |
| `sfx_enemy_hit_TEMP.wav` | 적 피격 | 100 CC0 SFX | `plop_02.ogg` | 0.14 |
| `sfx_enemy_die_TEMP.wav` | 적 처치 | RPG Sound Pack | `bubble2.wav` | 0.3 |
| `sfx_boss_appear_TEMP.wav` | 보스 싸움 시작 | 3 Dark Magic Spells | `fout-01.flac` | 2.2 |
| `sfx_boss_die_TEMP.wav` | 보스 처치 | Win Jingle | `WinFantasia.wav` | 3.0 |
| `sfx_fight_start_TEMP.wav` | 싸움 시작 | Sci-Fi Sounds | `forceField_000.ogg` | 0.68 |
| `sfx_room_clear_TEMP.wav` | 방 클리어 | 85 Music Jingles | `jingles_PIZZA02.ogg` | 0.95 |
| `sfx_map_clear_TEMP.wav` | 맵 클리어 | Win Jingle | `WinVibraphone.wav` | 2.6 |
| `sfx_run_clear_TEMP.wav` | 판 클리어 | Win Jingle | `WinStrings.wav` | 2.69 |
| `sfx_game_over_TEMP.wav` | 전멸 | 85 Music Jingles | `jingles_PIZZA14.ogg` | 0.9 |
| `sfx_result_TEMP.wav` | 결과 화면 | Win Jingle | `WinPizzicato.wav` | 2.4 |
| `sfx_coin_TEMP.wav` | 재화 줍기 | 80 CC0 RPG SFX | `item_gem_01.ogg` | 0.2 |
| `sfx_item_get_TEMP.wav` | 아이템 얻음 | 7 Assorted Sound Effects (Menu, Level Up) | `Item Pickup.mp3` | 0.39 |
| `sfx_item_get_high_TEMP.wav` | 전설·신화·진화의 돌 얻음 | 7 Assorted Sound Effects (Menu, Level Up) | `Ability Learn.mp3` | 1.8 |
| `sfx_consumable_use_TEMP.wav` | 소모품 사용 | Positive Sound | `positive.ogg` | 1.2 |
| `sfx_deny_TEMP.wav` | 안 됨 (재화 부족 등) | 7 Assorted Sound Effects (Menu, Level Up) | `Menu Error.mp3` | 0.37 |
| `sfx_evolve_TEMP.wav` | 진화 | 7 Assorted Sound Effects (Menu, Level Up) | `Level Up.mp3` | 2.4 |
| `sfx_interact_TEMP.wav` | F로 쓰기 (마을 시설, 봉인된 벽) | Interface Sounds | `select_006.ogg` | 0.18 |
| `sfx_chest_open_TEMP.wav` | 상자 열림 | Fantasy Magic Spell | `fantasy_magic_button_1.mp3` | 1.3 |
| `sfx_cards_show_TEMP.wav` | 고르기 카드 뜸 | Interface Sounds | `maximize_006.ogg` | 0.37 |
| `sfx_card_pick_TEMP.wav` | 카드 고름 | 7 Assorted Sound Effects (Menu, Level Up) | `Menu Confirm.mp3` | 0.47 |
| `sfx_door_pass_TEMP.wav` | 다음 방으로 | Digital Audio (63 Digital sound effects) | `phaseJump2.mp3` | 0.31 |
| `sfx_portal_open_TEMP.wav` | 포털 열림 | Magic Spell SFX | `magical_2.ogg` | 1.38 |
| `sfx_warp_TEMP.wav` | 포털 이동 (판 시작, 다음 맵) | Teleport Spell | `teleport.wav` | 1.3 |
| `sfx_wall_hit_TEMP.wav` | 금 간 벽 때림 | 80 CC0 RPG SFX | `item_stone_01.ogg` | 0.4 |
| `sfx_wall_break_TEMP.wav` | 금 간 벽 부서짐 | Sci-Fi Sounds | `explosionCrunch_002.ogg` | 1.0 |
| `sfx_seal_open_TEMP.wav` | 봉인된 벽 열림 | Magic Spell SFX | `magical_7.ogg` | 1.5 |
| `sfx_ping_TEMP.wav` | 핑 | Bell dings/chimes | `bell_ding1.wav` | 0.6 |
| `sfx_shop_open_TEMP.wav` | 상점 열기 | Bell dings/chimes | `bell_ding2.wav` | 0.9 |
| `sfx_buy_TEMP.wav` | 사기 (재화 씀) | 80 CC0 RPG SFX | `item_coins_01.ogg` | 0.33 |
| `sfx_slot_spin_TEMP.wav` | 슬롯머신 도는 중 | Interface Sounds | `scroll_002.ogg` | 0.97 |
| `sfx_slot_stop_TEMP.wav` | 슬롯머신 멈춤 | Digital Audio (63 Digital sound effects) | `twoTone2.mp3` | 0.6 |
| `sfx_inv_place_TEMP.wav` | 궤도에 넣기 | Interface Sounds | `drop_003.ogg` | 0.08 |
| `sfx_inv_remove_TEMP.wav` | 궤도에서 빼기 | Interface Sounds | `back_004.ogg` | 0.06 |
| `sfx_inv_rotate_TEMP.wav` | 고리 돌리기 | Interface Sounds | `switch_002.ogg` | 0.13 |
| `sfx_spoke_lock_TEMP.wav` | 줄기 잠금 | Atmospheric Interaction Sound Pack (Krank) | `space/wall.wav` | 0.6 |
| `sfx_synergy_on_TEMP.wav` | 시너지 켜짐 | Magic Spell SFX | `magical_6.ogg` | 1.11 |
| `sfx_meta_buy_TEMP.wav` | 별빛으로 구매 | Interface Sounds | `confirmation_002.ogg` | 0.5 |
| `sfx_ui_hover_TEMP.wav` | 버튼 위에 올림 | Interface Sounds | `select_002.ogg` | 0.03 |
| `sfx_ui_click_TEMP.wav` | 버튼 누름 | Interface Sounds | `pluck_002.ogg` | 0.11 |
| `sfx_ui_open_TEMP.wav` | 창 열기 | Interface Sounds | `maximize_008.ogg` | 0.21 |
| `sfx_ui_close_TEMP.wav` | 창 닫기 | Interface Sounds | `minimize_008.ogg` | 0.21 |
